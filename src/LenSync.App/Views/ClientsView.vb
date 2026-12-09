Option Strict On
Option Explicit On
Option Infer On

Imports System.Globalization
Imports LenSync.App.Drawers
Imports LenSync.App.Kit
Imports LenSync.App.Shell
Imports LenSync.Core.Common
Imports LenSync.Core.Models
Imports LenSync.Core.Services

Namespace Views

    ''' <summary>
    ''' Clients (PLAN.md §6.2): live search (filters as you type), Show archived, list with visit counts,
    ''' profile in the inspector, add/edit in a drawer. Archive/Restore is Owner only.
    ''' </summary>
    Public NotInheritable Class ClientsView
        Inherits ModuleView

        Private ReadOnly _en As CultureInfo = CultureInfo.GetCultureInfo("en-US")
        Private ReadOnly txtSearch As New LsInput With {.Glyph = Glyphs.Search, .Placeholder = "Name, mobile or Messenger name", .MaxLength = 80}
        Private ReadOnly chkArchived As New LsCheck With {.Text = "Show archived"}
        Private ReadOnly lblCount As New LsText With {.ForeColor = Theme.Slate, .TextAlign = ContentAlignment.MiddleRight}
        Private ReadOnly pnlList As New LsCard With {.HasShadow = False}
        Private ReadOnly dgvClients As New LsGrid With {.EmptyText = "No clients yet. Add the first one with New client."}
        Private ReadOnly btnNewClient As New LsButton With {.Text = "New client", .Kind = LsButtonKind.Primary, .Glyph = Glyphs.Add}
        Private ReadOnly tmrSearch As New Timer With {.Interval = 250}
        Private ReadOnly _inspector As ClientInspector
        Private _drawer As ClientDrawer
        Private _loading As Boolean

        Public Sub New(svc As AppServices, user As SessionUser)
            MyBase.New(svc, user)
            Title = "Clients"
            Subtitle = "Who the studio photographs. Archived clients keep their history."
            AddHeaderAction(btnNewClient)

            _inspector = New ClientInspector(Permissions.Allows(user, Permission.ArchiveClients))
            AddHandler _inspector.EditRequested, Sub(s, e) EditSelected()
            AddHandler _inspector.ArchiveRequested, Sub(s, e) ToggleArchive()
            UseDetailPanel(_inspector)

            txtSearch.Height = txtSearch.PreferredFieldHeight() - Theme.Dpi(Theme.FieldErrorHeight)
            pnlList.Padding = New Padding(Theme.Dpi(1))
            dgvClients.Dock = DockStyle.Fill
            dgvClients.AddColumn("name", "Name", 26)
            dgvClients.AddColumn("mobile", "Mobile", 16)
            dgvClients.AddColumn("social", "Messenger / Facebook", 20)
            dgvClients.AddColumn("sessions", "Sessions", 11, alignRight:=True)
            dgvClients.AddColumn("cancelled", "Cancelled", 13, alignRight:=True)
            dgvClients.AddColumn("last", "Last visit", 16)
            pnlList.Controls.Add(dgvClients)
            Body.Controls.AddRange(New Control() {txtSearch, chkArchived, lblCount, pnlList})

            AddHandler btnNewClient.Click, Sub(s, e) OpenDrawer(Nothing)
            AddHandler txtSearch.ValueChanged, Sub(s, e)
                                                   tmrSearch.Stop()
                                                   tmrSearch.Start()
                                               End Sub
            AddHandler tmrSearch.Tick, Sub(s, e)
                                           tmrSearch.Stop()
                                           LoadList(SelectedId())
                                       End Sub
            AddHandler chkArchived.CheckedChanged, Sub(s, e) LoadList(SelectedId())
            AddHandler dgvClients.SelectionChanged, Sub(s, e)
                                                        If _loading Then Return
                                                        ShowSelected()
                                                        If dgvClients.Focused AndAlso SelectedId().HasValue Then OpenDetail()
                                                    End Sub
            AddHandler dgvClients.CellMouseClick, Sub(s, e) If e.RowIndex >= 0 AndAlso SelectedId().HasValue Then OpenDetail()
            AddHandler dgvClients.RowActivated, Sub(s, e) EditSelected()
            AddHandler dgvClients.CellFormatting, AddressOf FormatCell
            AddHandler Body.Resize, Sub(s, e) LayoutBody()
            LoadList(Nothing)
        End Sub

        Private Sub LayoutBody()
            Dim w = Body.ClientSize.Width
            Dim h = txtSearch.Height
            txtSearch.Bounds = New Rectangle(0, 0, Math.Min(Theme.Dpi(380), w \ 2), h)
            chkArchived.Bounds = New Rectangle(txtSearch.Right + Theme.Dpi(20), 0, Theme.Dpi(150), h)
            lblCount.Bounds = New Rectangle(chkArchived.Right, 0, Math.Max(0, w - chkArchived.Right), h)
            Dim top = h + Theme.Dpi(16)
            pnlList.Bounds = New Rectangle(0, top, w, Math.Max(0, Body.ClientSize.Height - top))
        End Sub

        Public Overrides Sub FocusSearch()
            txtSearch.SelectAll()
        End Sub

        Public Overrides ReadOnly Property HasSearch As Boolean
            Get
                Return True
            End Get
        End Property

        ''' <summary>The profile inspector shows appointment history and counts.</summary>
        Protected Overrides ReadOnly Property RefreshOnScheduleChange As Boolean
            Get
                Return True
            End Get
        End Property

        Public Overrides Sub RefreshView()
            LoadList(SelectedId())
        End Sub

        Private Function SelectedId() As Integer?
            Dim item = TryCast(dgvClients.SelectedItem, ClientListItem)
            Return If(item Is Nothing, CType(Nothing, Integer?), item.ClientId)
        End Function

        Private Sub LoadList(selectId As Integer?)
            Dim items As List(Of ClientListItem) = Nothing
            If Not TryRun(Sub() items = Svc.Clients.Search(txtSearch.Text, chkArchived.Checked), "The client list couldn't load.") Then Return
            _loading = True
            Try
                dgvClients.Rows.Clear()
                For Each c In items
                    Dim i = dgvClients.Rows.Add(
                        c.FullName & If(c.IsArchived, "  (archived)", ""),
                        Validators.FormatMobile(c.MobileNo),
                        If(c.SocialHandle, "—"),
                        c.Sessions.ToString(),
                        c.Cancelled.ToString(),
                        If(c.LastVisit.HasValue, c.LastVisit.Value.ToString(Theme.DateFormat, _en), "No visits yet"))
                    dgvClients.Rows(i).Tag = c
                Next
                Dim q = txtSearch.Text.Trim()
                dgvClients.EmptyText = If(q.Length > 0, $"No clients match ""{q}"".", "No clients yet. Add the first one with New client.")
                lblCount.Text = If(items.Count = 1, "1 client", $"{items.Count:N0} clients") & If(items.Count >= ClientService.SearchLimit, " (first 500, refine the search)", "")
                If selectId.HasValue Then dgvClients.SelectWhere(Function(o) DirectCast(o, ClientListItem).ClientId = selectId.Value)
                If dgvClients.CurrentRow Is Nothing AndAlso dgvClients.Rows.Count > 0 Then dgvClients.CurrentCell = dgvClients.Rows(0).Cells(0)
            Finally
                _loading = False
            End Try
            ShowSelected()
        End Sub

        Private Sub FormatCell(sender As Object, e As DataGridViewCellFormattingEventArgs)
            If e.RowIndex < 0 Then Return
            Dim item = TryCast(dgvClients.Rows(e.RowIndex).Tag, ClientListItem)
            If item Is Nothing Then Return
            If item.IsArchived Then
                e.CellStyle.ForeColor = Theme.Silver
            ElseIf e.ColumnIndex = 0 Then
                e.CellStyle.Font = Theme.BodyBold
            End If
        End Sub

        Private Sub ShowSelected()
            Dim id = SelectedId()
            If Not id.HasValue Then
                _inspector.ShowProfile(Nothing)
                CloseDetail()
                Return
            End If
            Dim p As ClientProfile = Nothing
            If TryRun(Sub() p = Svc.Clients.GetProfile(id.Value), "The client's profile couldn't load.") Then _inspector.ShowProfile(p)
        End Sub

        Private Sub EditSelected()
            Dim p = _inspector.Profile
            If p IsNot Nothing Then OpenDrawer(p.Client)
        End Sub

        Private Sub OpenDrawer(existing As Client)
            If _drawer IsNot Nothing AndAlso _drawer.IsOpen Then _drawer.CloseDrawer()
            _drawer = New ClientDrawer(Svc, User, existing)
            AddHandler _drawer.Saved, Sub(id)
                                          Toast(If(existing Is Nothing, "Client added.", "Client saved."))
                                          LoadList(id)
                                      End Sub
            AddHandler _drawer.OpenClientRequested, Sub(id)
                                                        _drawer.CloseDrawer()
                                                        If Not dgvClients.SelectWhere(Function(o) DirectCast(o, ClientListItem).ClientId = id) Then
                                                            ' The match may be archived or filtered out: clear filters and try again.
                                                            txtSearch.Text = String.Empty
                                                            chkArchived.Checked = True
                                                            LoadList(id)
                                                        End If
                                                    End Sub
            AddHandler _drawer.DrawerClosed, Sub(s, e) dgvClients.Focus()
            _drawer.OpenIn(Me)
            _drawer.FocusFirst()
        End Sub

        Private Sub ToggleArchive()
            Dim p = _inspector.Profile
            If p Is Nothing Then Return
            Dim c = p.Client
            If Not c.IsArchived Then
                If Not LsDialog.Confirm(FindForm(), $"Archive {c.FullName}?",
                    "Archived clients are hidden from lists and the booking form, but their history is kept. You can restore them any time with Show archived.",
                    "Archive", "Cancel") Then Return
            End If
            Dim r As Result = Nothing
            If Not TryRun(Sub() r = Svc.Clients.SetArchived(User, c.ClientId, Not c.IsArchived), "The client wasn't changed.") Then Return
            If Not r.Ok Then
                LsDialog.Warning(FindForm(), "Not changed", r.Message)
                Return
            End If
            Toast(r.Message)
            LoadList(c.ClientId)
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then
                tmrSearch.Dispose()
                _inspector.Dispose()
                If _drawer IsNot Nothing Then _drawer.Dispose()
            End If
            MyBase.Dispose(disposing)
        End Sub

    End Class

End Namespace
