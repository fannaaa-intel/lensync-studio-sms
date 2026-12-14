Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.App.Kit
Imports LenSync.App.Shell
Imports LenSync.Core.Common
Imports LenSync.Core.Models
Imports LenSync.Core.Services

Namespace Drawers

    ''' <summary>
    ''' The Deactivate switch of the package and add-on edit drawers (v1.9, client). Turning it on asks for the Owner's
    ''' password and takes effect at once; turning it off offers the item again. Edits still in the form are untouched.
    ''' </summary>
    Friend NotInheritable Class DeactivateToggle
        Inherits LsToggle

        Private ReadOnly _svc As AppServices
        Private ReadOnly _user As SessionUser
        Private ReadOnly _name As String
        Private ReadOnly _isPackage As Boolean
        Private ReadOnly _apply As Func(Of Boolean, Result)

        ''' <summary>The item was activated or deactivated; the message is for the toast.</summary>
        Public Event Changed(message As String)

        ''' <param name="apply">Saves the new state (True = active) and returns the service's answer.</param>
        Public Sub New(svc As AppServices, user As SessionUser, name As String, isPackage As Boolean, isActive As Boolean, apply As Func(Of Boolean, Result))
            _svc = svc
            _user = user
            _name = name
            _isPackage = isPackage
            _apply = apply
            Text = If(isPackage, "Deactivate this package", "Deactivate this add-on")
            Detail = "Hides it from new bookings. Past appointments and reports keep it."
            Checked = Not isActive
            AddHandler ToggleRequested, Sub(s, e) Ask()
        End Sub

        Private Sub Ask()
            Dim activate = Checked
            If Not activate AndAlso Not PasswordPrompt.Ask(FindForm(), _svc, _user, $"Deactivate {_name}?",
                    $"It {If(_isPackage, "can no longer be booked", "can no longer be added to new bookings")}. You can turn it back on any time. Enter your password to continue.", "Deactivate") Then Return
            Try
                Dim r = _apply(activate)
                If Not r.Ok Then
                    LsDialog.Warning(FindForm(), "Not changed", r.Message)
                    Return
                End If
                Checked = Not activate
                RaiseEvent Changed(r.Message)
            Catch ex As Exception
                AppLog.Error("Changing an item's active state failed.", ex)
                LsDialog.Error(FindForm(), "Nothing was changed.", "LenSync couldn't reach the database.")
            End Try
        End Sub

    End Class

    ''' <summary>
    ''' Add or edit a package (PLAN.md §6.3; v1.7 adds what the poster shows: enhanced photos, soft copy of all raw
    ''' photos and a poster photo). Owner only; the service checks the role again.
    ''' </summary>
    Public NotInheritable Class PackageDrawer
        Inherits FormDrawer

        Private ReadOnly _svc As AppServices
        Private ReadOnly _user As SessionUser
        Private ReadOnly _id As Integer
        Private ReadOnly txtName As New LsInput With {.LabelText = "Package name", .Required = True, .MaxLength = 80}
        Private ReadOnly cboCategory As New LsSelect With {.LabelText = "Category"}
        Private ReadOnly txtPrice As New LsInput With {.LabelText = "Base price (₱)", .Required = True, .MaxLength = 12, .Placeholder = "800.00"}
        Private ReadOnly txtDuration As New LsInput With {.LabelText = "Session length (min)", .Required = True, .MaxLength = 3, .HintText = "5-minute steps. Drives availability."}
        Private ReadOnly txtPax As New LsInput With {.LabelText = "Pax included", .Required = True, .MaxLength = 2}
        Private ReadOnly txtPaxMax As New LsInput With {.LabelText = "Up to (optional)", .MaxLength = 2, .HintText = "With the Additional pax add-on"}
        Private ReadOnly txtBackdrops As New LsInput With {.LabelText = "Backdrops included", .MaxLength = 2}
        Private ReadOnly txtPrints As New LsInput With {.LabelText = "Printed 4R copies", .MaxLength = 2}
        Private ReadOnly txtEnhanced As New LsInput With {.LabelText = "Enhanced photos", .MaxLength = 3, .HintText = "Edited photos included"}
        Private ReadOnly chkRaw As New LsCheck With {.Text = "Soft copy of all raw photos", .Checked = True}
        Private ReadOnly txtDescription As New LsInput With {.LabelText = "Description (optional)", .MaxLength = 1000, .Multiline = True, .BoxHeight96 = 84}
        Private ReadOnly pckPhoto As New PhotoPicker()
        Private _photo As Byte()
        Private _photoChanged As Boolean

        Public Event Saved(packageId As Integer)
        ''' <summary>Activated or deactivated with the switch; the drawer stays open.</summary>
        Public Event ActiveChanged(message As String)

        Public Sub New(svc As AppServices, user As SessionUser, existing As Package)
            MyBase.New(500)
            _svc = svc
            _user = user
            _id = If(existing Is Nothing, 0, existing.PackageId)
            Title = If(existing Is Nothing, "Add a package", "Edit package")
            Subtitle = If(existing Is Nothing, "New package", existing.Name)
            FooterHint = "Past bookings keep the price they were booked at."
            btnSave.Text = If(existing Is Nothing, "Add package", "Save changes")

            For Each c In PackageCategories.All
                cboCategory.Items.Add(New LsSelectItem(c, c))
            Next
            cboCategory.Height = txtPrice.Height
            Dim p = If(existing, New Package With {.Category = "Solo", .DurationMin = 15, .PaxIncluded = 1, .BackdropsIncluded = 1, .RawSoftcopy = True})
            If existing IsNot Nothing Then txtName.Text = p.Name
            cboCategory.SelectValue(p.Category)
            txtPrice.Text = If(existing Is Nothing, "", p.BasePrice.ToString("0.00", Globalization.CultureInfo.InvariantCulture))
            txtDuration.Text = p.DurationMin.ToString()
            txtPax.Text = p.PaxIncluded.ToString()
            txtPaxMax.Text = If(p.PaxMax.HasValue, p.PaxMax.Value.ToString(), "")
            txtBackdrops.Text = p.BackdropsIncluded.ToString()
            txtPrints.Text = p.PrintsIncluded.ToString()
            txtEnhanced.Text = p.EnhancedPhotos.ToString()
            chkRaw.Checked = p.RawSoftcopy
            txtDescription.Text = p.Description
            If existing IsNot Nothing AndAlso existing.HasPhoto Then
                Try
                    _photo = _svc.Catalog.GetPackagePhoto(existing.PackageId)
                Catch ex As Exception
                    AppLog.Error("The package photo couldn't load.", ex)
                End Try
            End If
            pckPhoto.SetPhoto(_photo)

            Section("Package")
            Stack(txtName)
            StackRow(cboCategory, txtPrice)
            Section("What's included")
            StackRow(txtDuration, txtPax)
            StackRow(txtPaxMax, txtBackdrops)
            StackRow(txtPrints, txtEnhanced)
            Stack(chkRaw, 12)
            Stack(txtDescription)
            Section("Poster photo")
            Stack(pckPhoto, 12)
            If existing IsNot Nothing Then
                Section("Availability")
                Dim tgl As New DeactivateToggle(svc, user, existing.Name, True, existing.IsActive, Function(active) _svc.Catalog.SetPackageActive(_user, _id, active))
                AddHandler tgl.Changed, Sub(message) RaiseEvent ActiveChanged(message)
                Stack(tgl, 12)
            End If

            AddHandler pckPhoto.ChooseRequested, Sub(s, e) ChoosePhoto()
            AddHandler pckPhoto.RemoveRequested, Sub(s, e) RemovePhoto()
        End Sub

        Public Sub FocusFirst()
            txtName.Focus()
        End Sub

        ''' <summary>PNG or JPG; turned upright, shrunk to at most 1200 px and 1 MB (JPEG) before it is kept.</summary>
        Private Sub ChoosePhoto()
            Using dlg As New OpenFileDialog With {.Title = "Choose the package photo", .Filter = "Photos (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg", .Multiselect = False}
                If dlg.ShowDialog(FindForm()) <> DialogResult.OK Then Return
                Dim bytes As Byte()
                Try
                    Cursor.Current = Cursors.WaitCursor
                    bytes = ImageTools.ShrinkPhoto(dlg.FileName, CatalogService.MaxPhotoSide, CatalogService.MaxPhotoBytes)
                Catch ex As Exception
                    AppLog.Error("The package photo couldn't be read.", ex)
                    LsDialog.Warning(FindForm(), "That photo couldn't be opened.", "Choose a PNG or JPG file.")
                    Return
                Finally
                    Cursor.Current = Cursors.Default
                End Try
                _photo = bytes
                _photoChanged = True
                pckPhoto.SetPhoto(_photo)
            End Using
        End Sub

        Private Sub RemovePhoto()
            _photo = Nothing
            _photoChanged = True
            pckPhoto.SetPhoto(Nothing)
        End Sub

        Private Function ReadWhole(box As LsInput, ByRef value As Integer, Optional optionalBlank As Boolean = False) As Boolean
            If optionalBlank AndAlso box.Text.Trim().Length = 0 Then Return True
            If Validators.TryParseWhole(box.Text, value) Then Return True
            box.SetError("Enter a whole number.")
            box.Focus()
            Return False
        End Function

        Protected Overrides Sub SaveClicked()
            Dim price As Decimal
            If Not Validators.TryParseMoney(txtPrice.Text, price) Then
                ShowError("Enter an amount like 800 or 1,250.50.", txtPrice)
                Return
            End If
            Dim duration, pax, paxMax, backdrops, prints, enhanced As Integer
            If Not ReadWhole(txtDuration, duration) Then Return
            If Not ReadWhole(txtPax, pax) Then Return
            If Not ReadWhole(txtPaxMax, paxMax, optionalBlank:=True) Then Return
            If Not ReadWhole(txtBackdrops, backdrops) Then Return
            If Not ReadWhole(txtPrints, prints) Then Return
            If Not ReadWhole(txtEnhanced, enhanced, optionalBlank:=True) Then Return
            Dim p As New Package With {
                .PackageId = _id, .Name = txtName.Text, .Category = CStr(cboCategory.SelectedValue), .BasePrice = price,
                .DurationMin = duration, .PaxIncluded = pax,
                .PaxMax = If(txtPaxMax.Text.Trim().Length = 0, CType(Nothing, Integer?), paxMax),
                .BackdropsIncluded = backdrops, .PrintsIncluded = prints, .EnhancedPhotos = enhanced, .RawSoftcopy = chkRaw.Checked,
                .Description = txtDescription.Text,
                .Photo = _photo, .PhotoChanged = _photoChanged}
            Try
                Dim r = _svc.Catalog.SavePackage(_user, p)
                If Not r.Ok Then
                    Dim target As LsInput = Nothing
                    Select Case r.Field
                        Case "name" : target = txtName
                        Case "price" : target = txtPrice
                        Case "duration" : target = txtDuration
                        Case "pax" : target = txtPax
                        Case "paxMax" : target = txtPaxMax
                        Case "backdrops" : target = txtBackdrops
                        Case "prints" : target = txtPrints
                        Case "enhanced" : target = txtEnhanced
                        Case "description" : target = txtDescription
                    End Select
                    ShowError(r.Message, target)
                    Return
                End If
                RaiseEvent Saved(r.Value)
                CloseDrawer()
            Catch ex As Exception
                AppLog.Error("Saving a package failed.", ex)
                LsDialog.Error(FindForm(), "The package wasn't saved.", "LenSync couldn't reach the database. Nothing was changed.")
            End Try
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then pckPhoto.SetPhoto(Nothing)
            MyBase.Dispose(disposing)
        End Sub

        ''' <summary>
        ''' The poster photo field: the photo in a white frame (cropped like the poster), "Choose photo…" and
        ''' "Remove photo", and a line about where the photo should come from.
        ''' </summary>
        Private NotInheritable Class PhotoPicker
            Inherits Control

            Private ReadOnly btnChoose As New LsButton With {.Text = "Choose photo…", .Kind = LsButtonKind.Secondary, .Glyph = Glyphs.Picture}
            Private ReadOnly btnRemove As New LsButton With {.Text = "Remove photo", .Kind = LsButtonKind.Ghost, .Glyph = Glyphs.Cancel}
            Private _image As Bitmap
            Private _info As String = String.Empty

            Public Event ChooseRequested As EventHandler
            Public Event RemoveRequested As EventHandler

            Public Sub New()
                SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or ControlStyles.UserPaint, True)
                BackColor = Theme.White
                Height = Theme.Dpi(168)
                Controls.AddRange(New Control() {btnChoose, btnRemove})
                AddHandler btnChoose.Click, Sub(s, e) RaiseEvent ChooseRequested(Me, EventArgs.Empty)
                AddHandler btnRemove.Click, Sub(s, e) RaiseEvent RemoveRequested(Me, EventArgs.Empty)
            End Sub

            Public Sub SetPhoto(bytes As Byte())
                If _image IsNot Nothing Then _image.Dispose()
                _image = ImageTools.FromBytes(bytes)
                _info = If(_image Is Nothing, "No photo yet. The poster shows the studio logo instead.",
                           $"{_image.Width} × {_image.Height} px · {Math.Max(1, bytes.Length \ 1024)} KB")
                btnRemove.Visible = _image IsNot Nothing
                Invalidate()
            End Sub

            Private ReadOnly Property Frame As Rectangle
                Get
                    Return New Rectangle(0, 0, Theme.Dpi(128), Height - 1)
                End Get
            End Property

            Protected Overrides Sub OnLayout(e As LayoutEventArgs)
                MyBase.OnLayout(e)
                Dim x = Frame.Right + Theme.Dpi(18)
                Dim w = Math.Max(Theme.Dpi(120), Width - x)
                btnChoose.Bounds = New Rectangle(x, Theme.Dpi(2), Math.Min(w, btnChoose.PreferredWidth()), Theme.Dpi(Theme.ButtonHeight))
                btnRemove.Bounds = New Rectangle(x, btnChoose.Bottom + Theme.Dpi(8), Math.Min(w, btnRemove.PreferredWidth()), Theme.Dpi(Theme.ButtonHeight))
            End Sub

            Protected Overrides Sub OnPaint(e As PaintEventArgs)
                Dim g = e.Graphics
                Gfx.HighQuality(g)
                g.InterpolationMode = Drawing2D.InterpolationMode.HighQualityBicubic
                g.Clear(Theme.White)
                Dim f = Frame
                Gfx.FillRounded(g, Theme.White, f, Theme.DpiF(Theme.RadiusSmall))
                Gfx.DrawRounded(g, Theme.Mist, f, Theme.DpiF(Theme.RadiusSmall))
                Dim inner = Rectangle.Inflate(f, -Theme.Dpi(6), -Theme.Dpi(6))
                If _image IsNot Nothing Then
                    ' Cropped to the frame, the way the poster shows it.
                    Dim scale = Math.Max(inner.Width / CDbl(_image.Width), inner.Height / CDbl(_image.Height))
                    Dim sw = CSng(inner.Width / scale), sh = CSng(inner.Height / scale)
                    Using clip = Gfx.RoundedRect(inner, Theme.DpiF(4))
                        Dim st = g.Save()
                        g.SetClip(clip, Drawing2D.CombineMode.Intersect)
                        g.DrawImage(_image, inner, New RectangleF((_image.Width - sw) / 2, (_image.Height - sh) / 2, sw, sh), GraphicsUnit.Pixel)
                        g.Restore(st)
                    End Using
                Else
                    Gfx.FillRounded(g, Theme.Snow, inner, Theme.DpiF(4))
                    Gfx.Glyph(g, Glyphs.Picture, 20.0F, Theme.Silver, inner)
                End If
                Dim x = f.Right + Theme.Dpi(18)
                Dim y = Theme.Dpi(2) + Theme.Dpi(Theme.ButtonHeight) * 2 + Theme.Dpi(18)
                Dim w = Width - x
                Gfx.Text(g, _info, Theme.Small, Theme.Charcoal, New Rectangle(x, y, w, Theme.Dpi(20)))
                Gfx.Paragraph(g, "PNG or JPG, shrunk to 1200 px and 1 MB. Use the studio's own photo or a free-license one.",
                              Theme.Hint, Theme.Slate, New Rectangle(x, y + Theme.Dpi(22), w, Theme.Dpi(40)))
            End Sub

        End Class

    End Class

    ''' <summary>Add or edit an add-on. Extra minutes lengthen the session it's added to.</summary>
    Public NotInheritable Class AddonDrawer
        Inherits FormDrawer

        Private ReadOnly _svc As AppServices
        Private ReadOnly _user As SessionUser
        Private ReadOnly _id As Integer
        Private ReadOnly txtName As New LsInput With {.LabelText = "Add-on name", .Required = True, .MaxLength = 80}
        Private ReadOnly txtUnit As New LsInput With {.LabelText = "Unit", .Required = True, .MaxLength = 20, .HintText = "each, person, print, pack…"}
        Private ReadOnly txtPrice As New LsInput With {.LabelText = "Price per unit (₱)", .Required = True, .MaxLength = 12}
        Private ReadOnly txtExtra As New LsInput With {.LabelText = "Extra minutes per unit", .MaxLength = 3, .HintText = "0 if it adds no time"}

        Public Event Saved(addonId As Integer)
        ''' <summary>Activated or deactivated with the switch; the drawer stays open.</summary>
        Public Event ActiveChanged(message As String)

        Public Sub New(svc As AppServices, user As SessionUser, existing As Addon)
            MyBase.New(440)
            _svc = svc
            _user = user
            _id = If(existing Is Nothing, 0, existing.AddonId)
            Title = If(existing Is Nothing, "Add an add-on", "Edit add-on")
            Subtitle = If(existing Is Nothing, "New add-on", existing.Name)
            FooterHint = "Add-ons are deactivated, never deleted."
            btnSave.Text = If(existing Is Nothing, "Add add-on", "Save changes")
            Dim a = If(existing, New Addon With {.UnitLabel = "each"})
            If existing IsNot Nothing Then
                txtName.Text = a.Name
                txtPrice.Text = a.Price.ToString("0.00", Globalization.CultureInfo.InvariantCulture)
            End If
            txtUnit.Text = a.UnitLabel
            txtExtra.Text = a.ExtraMin.ToString()
            Section("Add-on")
            Stack(txtName)
            StackRow(txtUnit, txtPrice)
            Stack(txtExtra)
            If existing IsNot Nothing Then
                Section("Availability")
                Dim tgl As New DeactivateToggle(svc, user, existing.Name, False, existing.IsActive, Function(active) _svc.Catalog.SetAddonActive(_user, _id, active))
                AddHandler tgl.Changed, Sub(message) RaiseEvent ActiveChanged(message)
                Stack(tgl, 12)
            End If
        End Sub

        Public Sub FocusFirst()
            txtName.Focus()
        End Sub

        Protected Overrides Sub SaveClicked()
            Dim price As Decimal
            If Not Validators.TryParseMoney(txtPrice.Text, price) Then
                ShowError("Enter an amount like 50 or 100.00.", txtPrice)
                Return
            End If
            Dim extra As Integer
            If txtExtra.Text.Trim().Length > 0 AndAlso Not Validators.TryParseWhole(txtExtra.Text, extra) Then
                ShowError("Enter a whole number of minutes.", txtExtra)
                Return
            End If
            Dim a As New Addon With {.AddonId = _id, .Name = txtName.Text, .UnitLabel = txtUnit.Text, .Price = price, .ExtraMin = extra}
            Try
                Dim r = _svc.Catalog.SaveAddon(_user, a)
                If Not r.Ok Then
                    Select Case r.Field
                        Case "name" : ShowError(r.Message, txtName)
                        Case "unit" : ShowError(r.Message, txtUnit)
                        Case "price" : ShowError(r.Message, txtPrice)
                        Case "extraMin" : ShowError(r.Message, txtExtra)
                        Case Else : ShowError(r.Message, Nothing)
                    End Select
                    Return
                End If
                RaiseEvent Saved(r.Value)
                CloseDrawer()
            Catch ex As Exception
                AppLog.Error("Saving an add-on failed.", ex)
                LsDialog.Error(FindForm(), "The add-on wasn't saved.", "LenSync couldn't reach the database. Nothing was changed.")
            End Try
        End Sub

    End Class

End Namespace
