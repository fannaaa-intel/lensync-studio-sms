Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.App.Drawers
Imports LenSync.App.Kit
Imports LenSync.App.Reports
Imports LenSync.App.Shell
Imports LenSync.Core.Common
Imports LenSync.Core.Models
Imports LenSync.Core.Services

Namespace Views

    ''' <summary>
    ''' Services (PLAN.md §6.3): Packages and Add-ons tabs. Everyone sees the price list; only the Owner adds,
    ''' edits, deactivates or re-activates items. v1.7: Packages show as marketing cards (the poster of each
    ''' package, <see cref="PackageCardBoard"/>) with "Save as image" and "Export all posters"; "Table view"
    ''' switches back to the list.
    ''' </summary>
    Public NotInheritable Class ServicesView
        Inherits ModuleView

        Private ReadOnly _canEdit As Boolean
        Private ReadOnly tabKinds As New LsTabs()
        Private ReadOnly chkInactive As New LsCheck With {.Text = "Show deactivated"}
        Private ReadOnly btnView As New LsButton With {.Kind = LsButtonKind.Ghost}
        Private ReadOnly pnlList As New LsCard With {.HasShadow = False}
        Private ReadOnly dgvPackages As New LsGrid With {.EmptyText = "No packages yet."}
        Private ReadOnly dgvAddons As New LsGrid With {.EmptyText = "No add-ons yet."}
        Private ReadOnly cardBoard As New PackageCardBoard()
        Private ReadOnly lblNote As LsText = LsText.Para(TableNote, Theme.Hint)
        Private ReadOnly btnNew As New LsButton With {.Text = "New package", .Kind = LsButtonKind.Primary, .Glyph = Glyphs.Add}
        Private ReadOnly btnExport As New LsButton With {.Text = "Export all posters", .Kind = LsButtonKind.Secondary, .Glyph = Glyphs.Save}
        Private ReadOnly _inspector As ServiceInspector
        Private _drawer As FormDrawer
        Private _loading As Boolean
        Private _buffer As Integer = 5
        Private _cardMode As Boolean = True
        Private _packages As New List(Of Package)
        Private _photos As New Dictionary(Of Integer, Image)
        Private ReadOnly _studio As New PosterStudio()

        Private Const TableNote As String =
            "Session length and pax are their own fields, so the availability calendar and the overlap check can use them. " &
            "Prices are copied into each appointment when it's booked, so later price changes never rewrite history."
        Private Const CardNote As String =
            "Click a poster to edit it. Save as image makes a 1080 × 1080 PNG for Facebook or Messenger; Export all posters saves every active one."
        Private Const CardNoteStaff As String =
            "Click a poster to see its details. Save as image makes a 1080 × 1080 PNG for Facebook or Messenger; Export all posters saves every active one."

        Public Sub New(svc As AppServices, user As SessionUser)
            MyBase.New(svc, user)
            _canEdit = Permissions.Allows(user, Permission.ManageServices)
            Title = "Services"
            Subtitle = If(_canEdit, "Packages and add-ons the studio offers.", "Packages and add-ons. Only the Owner can change prices.")
            btnNew.Visible = _canEdit
            AddHeaderAction(btnNew)
            AddHeaderAction(btnExport)

            _inspector = New ServiceInspector(_canEdit)
            AddHandler _inspector.EditRequested, Sub(s, e) EditSelected()
            AddHandler _inspector.ToggleActiveRequested, Sub(s, e) ToggleActive()
            UseDetailPanel(_inspector)

            tabKinds.AddTab("packages", "Packages", 0)
            tabKinds.AddTab("addons", "Add-ons", 0)
            pnlList.Padding = New Padding(Theme.Dpi(1))
            For Each g In {dgvPackages, dgvAddons}
                g.Dock = DockStyle.Fill
                Dim grid = g
                AddHandler g.SelectionChanged, Sub(s, e)
                                                   If _loading Then Return
                                                   ShowSelected()
                                                   If grid.Focused AndAlso grid.SelectedItem IsNot Nothing Then OpenDetail()
                                               End Sub
                AddHandler g.CellMouseClick, Sub(s, e) If e.RowIndex >= 0 AndAlso grid.SelectedItem IsNot Nothing Then OpenDetail()
                AddHandler g.RowActivated, Sub(s, e) EditSelected()
                AddHandler g.CellPainting, AddressOf PaintStatusCell
                AddHandler g.CellFormatting, AddressOf FormatCell
            Next
            dgvPackages.AddColumn("name", "Package", 30)
            dgvPackages.AddColumn("category", "Category", 10)
            dgvPackages.AddColumn("price", "Price", 10, alignRight:=True)
            dgvPackages.AddColumn("duration", "Length", 9, alignRight:=True)
            dgvPackages.AddColumn("pax", "Pax", 6, alignRight:=True)
            dgvPackages.AddColumn("backdrops", "Backdrops", 9, alignRight:=True)
            dgvPackages.AddColumn("prints", "Prints", 7, alignRight:=True)
            dgvPackages.AddColumn("enhanced", "Enhanced", 9, alignRight:=True)
            dgvPackages.AddColumn("status", "Status", 12)
            dgvAddons.AddColumn("name", "Add-on", 32)
            dgvAddons.AddColumn("unit", "Unit", 14)
            dgvAddons.AddColumn("price", "Price", 14, alignRight:=True)
            dgvAddons.AddColumn("extra", "Extra time", 14, alignRight:=True)
            dgvAddons.AddColumn("status", "Status", 14)
            pnlList.Controls.Add(dgvPackages)
            pnlList.Controls.Add(dgvAddons)
            cardBoard.EmptyText = If(_canEdit, "No packages yet. Add the first one with New package.", "No packages yet.")
            Body.Controls.AddRange(New Control() {tabKinds, btnView, chkInactive, pnlList, cardBoard, lblNote})

            AddHandler tabKinds.SelectedChanged, Sub(s, e) TabChanged()
            AddHandler chkInactive.CheckedChanged, Sub(s, e) LoadLists()
            AddHandler btnNew.Click, Sub(s, e) OpenDrawer(Nothing)
            AddHandler btnView.Click, Sub(s, e)
                                          _cardMode = Not _cardMode
                                          UpdateMode()
                                      End Sub
            AddHandler btnExport.Click, Sub(s, e) ExportAll()
            AddHandler cardBoard.CardClicked, Sub(p) CardClicked(p)
            AddHandler cardBoard.SaveRequested, Sub(card) SavePoster(card)
            AddHandler Body.Resize, Sub(s, e) LayoutBody()
            LoadLists()
            tabKinds.SelectKey("packages")
            UpdateMode()
        End Sub

        Private ReadOnly Property OnPackages As Boolean
            Get
                Return tabKinds.SelectedKey <> "addons"
            End Get
        End Property

        Private ReadOnly Property ActiveGrid As LsGrid
            Get
                Return If(OnPackages, dgvPackages, dgvAddons)
            End Get
        End Property

        ''' <summary>Packages as cards (default) or as the table; add-ons are always a table.</summary>
        Private ReadOnly Property ShowingCards As Boolean
            Get
                Return OnPackages AndAlso _cardMode
            End Get
        End Property

        Private Sub LayoutBody()
            Dim w = Body.ClientSize.Width
            Dim chkW = Theme.Dpi(150)
            btnView.Width = btnView.PreferredWidth()
            btnView.Height = Theme.Dpi(Theme.ButtonHeight)
            Dim viewW = If(OnPackages, btnView.Width + Theme.Dpi(12), 0)   ' not .Visible: it reads False while the view is hidden
            tabKinds.Bounds = New Rectangle(0, 0, Math.Max(0, w - chkW - viewW - Theme.Dpi(10)), tabKinds.Height)
            chkInactive.Bounds = New Rectangle(w - chkW, Theme.Dpi(8), chkW, Theme.Dpi(28))
            btnView.Location = New Point(w - chkW - viewW, Math.Max(0, (tabKinds.Height - btnView.Height) \ 2))
            lblNote.Width = w
            Dim noteTop = Body.ClientSize.Height - lblNote.Height
            lblNote.Location = New Point(0, noteTop)
            Dim top = tabKinds.Bottom + Theme.Dpi(14)
            Dim area As New Rectangle(0, top, w, Math.Max(0, noteTop - top - Theme.Dpi(12)))
            pnlList.Bounds = area
            cardBoard.Bounds = area
        End Sub

        Private Sub TabChanged()
            dgvPackages.Visible = OnPackages
            dgvAddons.Visible = Not OnPackages
            btnNew.Text = If(OnPackages, "New package", "New add-on")
            UpdateMode()
            ShowSelected()
        End Sub

        ''' <summary>Shows the cards or the table, and the buttons that belong to the packages tab.</summary>
        Private Sub UpdateMode()
            Dim cards = ShowingCards
            cardBoard.Visible = cards
            pnlList.Visible = Not cards
            btnView.Visible = OnPackages
            btnView.Text = If(_cardMode, "Table view", "Card view")
            btnView.Glyph = If(_cardMode, Glyphs.List, Glyphs.Tiles)
            btnExport.Visible = OnPackages
            lblNote.Text = If(cards, If(_canEdit, CardNote, CardNoteStaff), TableNote)
            If cards Then CloseDetail()
            PerformLayout()
            LayoutBody()
        End Sub

        Public Overrides Sub RefreshView()
            LoadLists()
        End Sub

        Private Sub LoadLists()
            Dim packages As List(Of Package) = Nothing
            Dim addons As List(Of Addon) = Nothing
            Dim photoBytes As Dictionary(Of Integer, Byte()) = Nothing
            Dim logoBytes As Byte() = Nothing
            Dim prof As StudioProfile = Nothing
            If Not TryRun(Sub()
                              packages = Svc.Catalog.ListPackages(chkInactive.Checked)
                              addons = Svc.Catalog.ListAddons(chkInactive.Checked)
                              photoBytes = Svc.Catalog.ListPackagePhotos()
                              logoBytes = Svc.StudioSettings.GetLogo()
                              prof = Svc.StudioSettings.GetProfile()
                          End Sub, "The price list couldn't load.") Then Return
            If prof IsNot Nothing Then _buffer = prof.BufferMin
            _packages = packages
            Dim selPackage = TryCast(dgvPackages.SelectedItem, Package)
            Dim selAddon = TryCast(dgvAddons.SelectedItem, Addon)
            FillPackages(packages, If(selPackage Is Nothing, 0, selPackage.PackageId))
            FillAddons(addons, If(selAddon Is Nothing, 0, selAddon.AddonId))
            FillCards(photoBytes, logoBytes, prof)
            tabKinds.SetCount("packages", packages.Where(Function(p) p.IsActive).Count())
            tabKinds.SetCount("addons", addons.Where(Function(a) a.IsActive).Count())
            ShowSelected()
        End Sub

        ''' <summary>"PACKAGE #n" numbers: active packages in list order (price, then name), 1 up. Deactivated ones get none.</summary>
        Private Function PosterNumbers() As Dictionary(Of Integer, Integer)
            Dim map As New Dictionary(Of Integer, Integer)
            Dim n = 0
            For Each p In _packages.Where(Function(x) x.IsActive)
                n += 1
                map(p.PackageId) = n
            Next
            Return map
        End Function

        Private Sub FillCards(photoBytes As Dictionary(Of Integer, Byte()), logoBytes As Byte(), prof As StudioProfile)
            Dim oldPhotos = _photos
            Dim oldLogo = _studio.Logo
            _photos = New Dictionary(Of Integer, Image)
            For Each kv In If(photoBytes, New Dictionary(Of Integer, Byte()))
                Dim img = ImageTools.FromBytes(kv.Value)
                If img IsNot Nothing Then _photos(kv.Key) = img
            Next
            _studio.Logo = ImageTools.FromBytes(logoBytes)
            _studio.Name = If(prof Is Nothing, "", prof.StudioName)
            _studio.Line = If(prof Is Nothing, "", If(Not String.IsNullOrWhiteSpace(prof.ContactNo), prof.ContactNo, If(prof.Address, "")))
            cardBoard.SetCards(_packages, PosterNumbers(), _photos, _studio, _canEdit)
            ' The old cards are gone now, so the images they borrowed can go too.
            For Each img In oldPhotos.Values
                img.Dispose()
            Next
            oldLogo?.Dispose()
        End Sub

        Private Sub FillPackages(list As List(Of Package), selectId As Integer)
            _loading = True
            Try
                dgvPackages.Rows.Clear()
                For Each p In list
                    Dim i = dgvPackages.Rows.Add(p.Name, p.Category, Validators.FormatMoney(p.BasePrice), $"{p.DurationMin} min", p.PaxText,
                                                 p.BackdropsIncluded.ToString(), p.PrintsIncluded.ToString(), p.EnhancedPhotos.ToString(), If(p.IsActive, "Active", "Deactivated"))
                    dgvPackages.Rows(i).Tag = p
                Next
                If selectId > 0 Then dgvPackages.SelectWhere(Function(o) DirectCast(o, Package).PackageId = selectId)
            Finally
                _loading = False
            End Try
        End Sub

        Private Sub FillAddons(list As List(Of Addon), selectId As Integer)
            _loading = True
            Try
                dgvAddons.Rows.Clear()
                For Each a In list
                    Dim i = dgvAddons.Rows.Add(a.Name, a.UnitLabel, Validators.FormatMoney(a.Price), If(a.ExtraMin > 0, $"+{a.ExtraMin} min", "—"), If(a.IsActive, "Active", "Deactivated"))
                    dgvAddons.Rows(i).Tag = a
                Next
                If selectId > 0 Then dgvAddons.SelectWhere(Function(o) DirectCast(o, Addon).AddonId = selectId)
            Finally
                _loading = False
            End Try
        End Sub

        Private Sub FormatCell(sender As Object, e As DataGridViewCellFormattingEventArgs)
            If e.RowIndex < 0 Then Return
            Dim g = DirectCast(sender, LsGrid)
            Dim tag = g.Rows(e.RowIndex).Tag
            Dim active = If(TypeOf tag Is Package, DirectCast(tag, Package).IsActive, DirectCast(tag, Addon).IsActive)
            If Not active Then
                e.CellStyle.ForeColor = Theme.Silver
            ElseIf e.ColumnIndex = 0 Then
                e.CellStyle.Font = Theme.BodyBold
            End If
        End Sub

        Private Sub PaintStatusCell(sender As Object, e As DataGridViewCellPaintingEventArgs)
            Dim g = DirectCast(sender, LsGrid)
            If e.RowIndex < 0 OrElse g.Columns(e.ColumnIndex).Name <> "status" Then Return
            Dim text = CStr(e.Value)
            LsGrid.PaintPill(e, text, text = "Active")
        End Sub

        Private Sub ShowSelected()
            Dim item = ActiveGrid.SelectedItem
            If TypeOf item Is Package Then
                _inspector.ShowPackage(DirectCast(item, Package), _buffer)
            ElseIf TypeOf item Is Addon Then
                _inspector.ShowAddon(DirectCast(item, Addon))
            Else
                _inspector.ShowNothing(OnPackages)
                CloseDetail()
            End If
        End Sub

        Private Sub EditSelected()
            If Not _canEdit Then Return
            Dim item = ActiveGrid.SelectedItem
            If item IsNot Nothing Then OpenDrawer(item)
        End Sub

        Private Sub OpenDrawer(item As Object)
            If Not _canEdit Then Return
            If _drawer IsNot Nothing AndAlso _drawer.IsOpen Then _drawer.CloseDrawer()
            If OnPackages Then
                Dim d As New PackageDrawer(Svc, User, TryCast(item, Package))
                AddHandler d.Saved, Sub(id)
                                        Toast(If(item Is Nothing, "Package added.", "Package saved."))
                                        LoadLists()
                                        dgvPackages.SelectWhere(Function(o) DirectCast(o, Package).PackageId = id)
                                    End Sub
                _drawer = d
                d.OpenIn(Me)
                d.FocusFirst()
            Else
                Dim d As New AddonDrawer(Svc, User, TryCast(item, Addon))
                AddHandler d.Saved, Sub(id)
                                        Toast(If(item Is Nothing, "Add-on added.", "Add-on saved."))
                                        LoadLists()
                                        dgvAddons.SelectWhere(Function(o) DirectCast(o, Addon).AddonId = id)
                                    End Sub
                _drawer = d
                d.OpenIn(Me)
                d.FocusFirst()
            End If
        End Sub

        ' ---------------------------------------------------------------- cards and posters
        ''' <summary>Owner: edit the package. Staff: its details slide in (they can't edit).</summary>
        Private Sub CardClicked(p As Package)
            If _canEdit Then
                OpenDrawer(p)
                Return
            End If
            _loading = True
            dgvPackages.SelectWhere(Function(o) DirectCast(o, Package).PackageId = p.PackageId)
            _loading = False
            _inspector.ShowPackage(p, _buffer)
            OpenDetail()
        End Sub

        ''' <summary>Pictures\LenSync Posters (made on first use), or Pictures when it can't be made.</summary>
        Private Shared Function PostersFolder() As String
            Dim pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)
            Try
                Dim folder = IO.Path.Combine(pictures, "LenSync Posters")
                IO.Directory.CreateDirectory(folder)
                Return folder
            Catch ex As Exception When TypeOf ex Is IO.IOException OrElse TypeOf ex Is UnauthorizedAccessException
                Return pictures
            End Try
        End Function

        Private Function PosterFor(p As Package, number As Integer) As PosterData
            Dim photo As Image = Nothing
            _photos.TryGetValue(p.PackageId, photo)
            Return New PosterData With {.Package = p, .Number = number, .Photo = photo, .ForScreen = False,
                                        .StudioName = _studio.Name, .StudioLine = _studio.Line, .StudioLogo = _studio.Logo}
        End Function

        ''' <summary>"Save as image": the card's poster as a 1080 × 1080 PNG, then the saved-file box with Show in folder.</summary>
        Private Sub SavePoster(card As PackageCard)
            Using dlg As New SaveFileDialog With {
                .Title = "Save the poster", .Filter = "PNG image (*.png)|*.png", .DefaultExt = "png", .AddExtension = True,
                .FileName = PackageInclusions.PosterFileName(card.Number, card.Package.Name), .InitialDirectory = PostersFolder(), .OverwritePrompt = True}
                If dlg.ShowDialog(FindForm()) <> DialogResult.OK Then Return
                Try
                    Cursor.Current = Cursors.WaitCursor
                    IO.File.WriteAllBytes(dlg.FileName, PackagePoster.RenderPng(PosterFor(card.Package, card.Number)))
                Catch ex As Exception
                    SaveFeedback.ShowFailed(FindForm(), "Saving a package poster failed.", ex)
                    Return
                Finally
                    Cursor.Current = Cursors.Default
                End Try
                SaveFeedback.ShowSaved(FindForm(), dlg.FileName, "Poster saved.", "A 1080 × 1080 PNG, ready to post on Facebook or send on Messenger.")
            End Using
        End Sub

        ''' <summary>"Export all posters": every active package's poster into one folder ("Package 1 - Student Promo.png", …).</summary>
        Private Sub ExportAll()
            Dim active = _packages.Where(Function(p) p.IsActive).ToList()
            If active.Count = 0 Then
                Toast("There are no active packages to export.", LsToastKind.Warning)
                Return
            End If
            Dim folder As String
            Using dlg As New FolderBrowserDialog With {.Description = $"Choose where to save the {active.Count} package posters.", .SelectedPath = PostersFolder(), .ShowNewFolderButton = True}
                If dlg.ShowDialog(FindForm()) <> DialogResult.OK Then Return
                folder = dlg.SelectedPath
            End Using
            Dim numbers = PosterNumbers()
            Dim first As String = Nothing
            btnExport.SetBusy(True, "Exporting…")
            Try
                Cursor.Current = Cursors.WaitCursor
                For Each p In active
                    Dim n = numbers(p.PackageId)
                    Dim path = IO.Path.Combine(folder, PackageInclusions.PosterFileName(n, p.Name))
                    IO.File.WriteAllBytes(path, PackagePoster.RenderPng(PosterFor(p, n)))
                    If first Is Nothing Then first = path
                Next
            Catch ex As Exception
                SaveFeedback.ShowFailed(FindForm(), "Exporting package posters failed.", ex)
                Return
            Finally
                Cursor.Current = Cursors.Default
                btnExport.SetBusy(False)
            End Try
            SaveFeedback.ShowSaved(FindForm(), first, If(active.Count = 1, "1 poster saved.", $"{active.Count} posters saved."),
                                   "One 1080 × 1080 PNG per active package, numbered like the cards.")
        End Sub

        Private Sub ToggleActive()
            Dim item = ActiveGrid.SelectedItem
            If item Is Nothing Then Return
            Dim r As Result = Nothing
            Dim pkg = TryCast(item, Package)
            If pkg IsNot Nothing Then
                If pkg.IsActive AndAlso Not LsDialog.Confirm(FindForm(), $"Deactivate {pkg.Name}?", "It disappears from the booking form but stays in past appointments and reports. You can activate it again any time.", "Deactivate", "Cancel") Then Return
                If Not TryRun(Sub() r = Svc.Catalog.SetPackageActive(User, pkg.PackageId, Not pkg.IsActive), "The package wasn't changed.") Then Return
            Else
                Dim a = DirectCast(item, Addon)
                If a.IsActive AndAlso Not LsDialog.Confirm(FindForm(), $"Deactivate {a.Name}?", "It can no longer be added to new bookings. Past bookings keep it.", "Deactivate", "Cancel") Then Return
                If Not TryRun(Sub() r = Svc.Catalog.SetAddonActive(User, a.AddonId, Not a.IsActive), "The add-on wasn't changed.") Then Return
            End If
            If Not r.Ok Then
                LsDialog.Warning(FindForm(), "Not changed", r.Message)
                Return
            End If
            If r.Message.Length > 0 Then Toast(r.Message)
            If Not chkInactive.Checked Then chkInactive.Checked = True Else LoadLists()
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then
                _inspector.Dispose()
                If _drawer IsNot Nothing Then _drawer.Dispose()
                cardBoard.Dispose()   ' the cards first: they borrow the images below
                For Each img In _photos.Values
                    img.Dispose()
                Next
                _studio.Logo?.Dispose()
            End If
            MyBase.Dispose(disposing)
        End Sub

    End Class

    ''' <summary>Package or add-on details in the inspector, with Edit and Activate/Deactivate for the Owner.</summary>
    Public NotInheritable Class ServiceInspector
        Inherits Panel

        Private ReadOnly _canEdit As Boolean
        Private _package As Package
        Private _addon As Addon
        Private _onPackages As Boolean = True
        Private _buffer As Integer
        Private ReadOnly btnEdit As New LsButton With {.Text = "Edit", .Kind = LsButtonKind.Primary, .Glyph = ChrW(&HE70F)}
        Private ReadOnly btnToggle As New LsButton With {.Kind = LsButtonKind.Secondary}
        Private _buttonsTop As Integer

        Public Event EditRequested As EventHandler
        Public Event ToggleActiveRequested As EventHandler

        Public Sub New(canEdit As Boolean)
            _canEdit = canEdit
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or ControlStyles.UserPaint, True)
            BackColor = Theme.White
            Dock = DockStyle.Fill
            Controls.Add(btnEdit)
            Controls.Add(btnToggle)
            AddHandler btnEdit.Click, Sub(s, e) RaiseEvent EditRequested(Me, EventArgs.Empty)
            AddHandler btnToggle.Click, Sub(s, e) RaiseEvent ToggleActiveRequested(Me, EventArgs.Empty)
            ShowNothing(True)
        End Sub

        Public Sub ShowPackage(p As Package, bufferMin As Integer)
            _package = p : _addon = Nothing : _onPackages = True : _buffer = bufferMin
            UpdateButtons(p.IsActive)
        End Sub

        Public Sub ShowAddon(a As Addon)
            _addon = a : _package = Nothing : _onPackages = False
            UpdateButtons(a.IsActive)
        End Sub

        Public Sub ShowNothing(onPackages As Boolean)
            _package = Nothing : _addon = Nothing : _onPackages = onPackages
            btnEdit.Visible = False
            btnToggle.Visible = False
            Invalidate()
        End Sub

        Private Sub UpdateButtons(active As Boolean)
            btnEdit.Visible = _canEdit
            btnToggle.Visible = _canEdit
            btnToggle.Text = If(active, "Deactivate", "Activate")
            btnToggle.Glyph = If(active, Glyphs.Cancel, Glyphs.Check)
            PerformLayout()
            Invalidate()
        End Sub

        Private ReadOnly Property Pad As Integer
            Get
                Return Theme.Dpi(24)
            End Get
        End Property

        Private ReadOnly Property InnerWidth As Integer
            Get
                Return Width - Pad * 2
            End Get
        End Property

        Private Function DescriptionText() As String
            If _package IsNot Nothing Then Return If(String.IsNullOrWhiteSpace(_package.Description), "No description.", _package.Description.Trim())
            Return String.Empty
        End Function

        Private Function SchedulingText() As String
            If _package IsNot Nothing Then
                Return $"Each booking blocks {_package.DurationMin} min plus a {_buffer}-min buffer. Add-ons with extra minutes make the block longer."
            End If
            If _addon IsNot Nothing Then
                Return If(_addon.ExtraMin > 0, $"Each unit adds {_addon.ExtraMin} min to the session, so fewer times fit that day.", "Adds no time to the session.")
            End If
            Return String.Empty
        End Function

        Protected Overrides Sub OnLayout(e As LayoutEventArgs)
            MyBase.OnLayout(e)
            Dim y = Theme.Dpi(24 + 18 + 30)
            If _package IsNot Nothing Then
                y += Gfx.MeasureParagraph(DescriptionText(), Theme.Small, InnerWidth).Height + Theme.Dpi(16)
                y += Theme.Dpi(24) * 9
            ElseIf _addon IsNot Nothing Then
                y += Theme.Dpi(24) * 3
            End If
            y += Theme.Dpi(18 + 28) + Gfx.MeasureParagraph(SchedulingText(), Theme.Small, InnerWidth).Height + Theme.Dpi(24)
            _buttonsTop = y
            Dim gap = Theme.Dpi(8), h = Theme.Dpi(Theme.ButtonHeight)
            Dim w = (InnerWidth - gap) \ 2
            btnEdit.Bounds = New Rectangle(Pad, y, w, h)
            btnToggle.Bounds = New Rectangle(Pad + w + gap, y, InnerWidth - w - gap, h)
        End Sub

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            g.Clear(Theme.White)
            Using pen As New Pen(Theme.Mist, 1)
                g.DrawLine(pen, 0, 0, 0, Height)
            End Using
            Dim y = Theme.Dpi(24)
            If _package Is Nothing AndAlso _addon Is Nothing Then
                Gfx.Text(g, If(_onPackages, "Package details", "Add-on details"), Theme.TitleSmall, Theme.Ink, New Rectangle(Pad, y + Theme.Dpi(4), InnerWidth, Theme.Dpi(26)))
                Gfx.Paragraph(g, "Select an item in the list to see what it includes and how it affects scheduling.", Theme.Small, Theme.Slate, New Rectangle(Pad, y + Theme.Dpi(42), InnerWidth, Theme.Dpi(60)))
                Return
            End If
            Dim caption = If(_package IsNot Nothing, $"{_package.Category.ToUpperInvariant()} PACKAGE", "ADD-ON")
            Dim active = If(_package IsNot Nothing, _package.IsActive, _addon.IsActive)
            Gfx.Text(g, caption & If(active, "", " · DEACTIVATED"), Theme.Caption, Theme.Slate, New Rectangle(Pad, y, InnerWidth, Theme.Dpi(18)))
            y += Theme.Dpi(18)
            Gfx.Text(g, If(_package IsNot Nothing, _package.Name, _addon.Name), Theme.TitleSmall, Theme.Ink, New Rectangle(Pad, y, InnerWidth, Theme.Dpi(28)))
            y += Theme.Dpi(30)
            If _package IsNot Nothing Then
                Dim desc = DescriptionText()
                Dim dh = Gfx.MeasureParagraph(desc, Theme.Small, InnerWidth).Height
                Gfx.Paragraph(g, desc, Theme.Small, Theme.Charcoal, New Rectangle(Pad, y, InnerWidth, dh))
                y += dh + Theme.Dpi(16)
                Row(g, "Base price", Validators.FormatMoney(_package.BasePrice), y) : y += Theme.Dpi(24)
                Row(g, "Session length", $"{_package.DurationMin} min", y) : y += Theme.Dpi(24)
                Row(g, "Pax included", If(_package.PaxMax.HasValue, $"{_package.PaxIncluded} (up to {_package.PaxMax.Value} with Additional pax)", _package.PaxIncluded.ToString()), y) : y += Theme.Dpi(24)
                Row(g, "Backdrops", _package.BackdropsIncluded.ToString(), y) : y += Theme.Dpi(24)
                Row(g, "Prints", $"{_package.PrintsIncluded} printed {PackageInclusions.PrintSize}", y) : y += Theme.Dpi(24)
                Row(g, "Enhanced", If(_package.EnhancedPhotos > 0, $"{_package.EnhancedPhotos} photos", "None"), y) : y += Theme.Dpi(24)
                Row(g, "Raw photos", If(_package.RawSoftcopy, "Soft copy of all raw photos", "Not included"), y) : y += Theme.Dpi(24)
                Row(g, "Poster photo", If(_package.HasPhoto, "Set", "None (the poster shows the logo)"), y) : y += Theme.Dpi(24)
                Row(g, "Status", If(_package.IsActive, "Active", "Deactivated (hidden from booking)"), y) : y += Theme.Dpi(24)
            Else
                Row(g, "Price", $"{Validators.FormatMoney(_addon.Price)} per {_addon.UnitLabel}", y) : y += Theme.Dpi(24)
                Row(g, "Extra time", If(_addon.ExtraMin > 0, $"+{_addon.ExtraMin} min per {_addon.UnitLabel}", "None"), y) : y += Theme.Dpi(24)
                Row(g, "Status", If(_addon.IsActive, "Active", "Deactivated"), y) : y += Theme.Dpi(24)
            End If
            y += Theme.Dpi(18)
            Gfx.Text(g, "EFFECT ON SCHEDULING", Theme.Caption, Theme.Slate, New Rectangle(Pad, y, InnerWidth, Theme.Dpi(18)))
            y += Theme.Dpi(28)
            Dim st = SchedulingText()
            Gfx.Paragraph(g, st, Theme.Small, Theme.Charcoal, New Rectangle(Pad, y, InnerWidth, Gfx.MeasureParagraph(st, Theme.Small, InnerWidth).Height))
            If Not _canEdit Then
                Dim note = "Only the Owner can change prices or activate and deactivate items."
                Gfx.Paragraph(g, note, Theme.Hint, Theme.Slate, New Rectangle(Pad, _buttonsTop, InnerWidth, Theme.Dpi(40)))
            Else
                Dim note = If(_package IsNot Nothing, "Packages are deactivated, never deleted. Inactive packages disappear from the booking form but stay in reports.",
                              "Add-ons are deactivated, never deleted.")
                Gfx.Paragraph(g, note, Theme.Hint, Theme.Slate, New Rectangle(Pad, _buttonsTop + Theme.Dpi(Theme.ButtonHeight + 14), InnerWidth, Theme.Dpi(60)))
            End If
        End Sub

        Private Sub Row(g As Graphics, key As String, value As String, y As Integer)
            Gfx.Text(g, key, Theme.Small, Theme.Slate, New Rectangle(Pad, y, Theme.Dpi(110), Theme.Dpi(22)))
            Gfx.Text(g, value, Theme.Label, Theme.Ink, New Rectangle(Pad + Theme.Dpi(116), y, InnerWidth - Theme.Dpi(116), Theme.Dpi(22)))
        End Sub

    End Class

End Namespace
