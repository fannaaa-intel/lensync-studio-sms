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
    ''' Appointments (PLAN.md §5, §6.4): live search by code, client or mobile; "When" and status filters; the list
    ''' with status pills; details and workflow buttons in the inspector; New / Edit / Reschedule in a drawer with
    ''' the availability calendar; Cancel with a reason. Nothing is ever deleted.
    ''' </summary>
    Public NotInheritable Class AppointmentsView
        Inherits ModuleView


        Private ReadOnly _en As CultureInfo = CultureInfo.GetCultureInfo("en-US")
        Private ReadOnly txtSearch As New LsInput With {.Glyph = Glyphs.Search, .Placeholder = "Code, client name or mobile", .MaxLength = 80}
        Private ReadOnly cboWhen As New LsSelect()
        Private ReadOnly cboStatus As New LsSelect()
        Private ReadOnly lblCount As New LsText With {.ForeColor = Theme.Slate, .TextAlign = ContentAlignment.MiddleRight}
        Private ReadOnly pnlList As New LsCard With {.HasShadow = False}
        Private ReadOnly dgvAppointments As New LsGrid()
        Private ReadOnly btnNewAppt As New LsButton With {.Text = "New appointment", .Kind = LsButtonKind.Primary, .Glyph = Glyphs.Add}
        Private ReadOnly tmrSearch As New Timer With {.Interval = 250}
        Private ReadOnly _inspector As New AppointmentInspector()
        Private ReadOnly _desk As AppointmentDesk
        Private _loading As Boolean

        Public Sub New(svc As AppServices, user As SessionUser)
            MyBase.New(svc, user)
            Title = "Appointments"
            Subtitle = "Every booking. Times come from the availability calendar, so they never overlap."
            AddHeaderAction(btnNewAppt)
            UseDetailPanel(_inspector)
            _desk = New AppointmentDesk(svc, user, Me)
            AddHandler _desk.Changed, Sub(id) AfterChange(id)
            AddHandler _desk.DrawerClosed, Sub(s, e) dgvAppointments.Focus()
            AddHandler _inspector.ActionRequested, Sub(a) _desk.Run(a, _inspector.Detail)
            AddHandler _inspector.SlipRequested, Sub(id) _desk.PrintSlip(id)
            AddHandler _inspector.CopyRequested, Sub(id) _desk.CopyConfirmation(id)
            AddHandler _inspector.OpenRequested, Sub(id) RevealAndSelect(id)

            For Each p In {(AppointmentPeriod.Upcoming, "Upcoming"), (AppointmentPeriod.Today, "Today"), (AppointmentPeriod.ThisWeek, "This week"),
                           (AppointmentPeriod.ThisMonth, "This month"), (AppointmentPeriod.Past30Days, "Past 30 days"), (AppointmentPeriod.All, "All dates")}
                cboWhen.Items.Add(New LsSelectItem(p.Item2, p.Item1))
            Next
            cboWhen.SelectedIndex = 0
            ' v1.7: Pending is the only status that is not finished, so it doubles as the "active" filter.
            cboStatus.Items.Add(New LsSelectItem("Pending (not finished)", New AppointmentStatus() {AppointmentStatus.Pending}))
            cboStatus.Items.Add(New LsSelectItem("Any status", New AppointmentStatus() {}))
            For Each s In [Enum].GetValues(GetType(AppointmentStatus)).Cast(Of AppointmentStatus)().Where(Function(x) x <> AppointmentStatus.Pending)
                cboStatus.Items.Add(New LsSelectItem(StatusCodes.Display(s), New AppointmentStatus() {s}))
            Next
            cboStatus.SelectedIndex = 0

            txtSearch.Height = txtSearch.PreferredFieldHeight() - Theme.Dpi(Theme.FieldErrorHeight)
            pnlList.Padding = New Padding(Theme.Dpi(1))
            dgvAppointments.Dock = DockStyle.Fill
            ' Minimum widths keep times and codes whole at 1280 × 720; client and package take the rest.
            ' The quoted amount is in the inspector ("not collected"), not in this scheduling list.
            dgvAppointments.AddColumn("date", "Date", 18).MinimumWidth = Theme.Dpi(196)   ' "Wed, September 30, 2026" in full (v1.7)
            dgvAppointments.AddColumn("time", "Time", 14).MinimumWidth = Theme.Dpi(138)
            dgvAppointments.AddColumn("ref", "Code", 12).MinimumWidth = Theme.Dpi(136)
            dgvAppointments.AddColumn("client", "Client", 24)
            dgvAppointments.AddColumn("package", "Package", 20)
            dgvAppointments.AddColumn("status", "Status", 12).MinimumWidth = Theme.Dpi(126)
            pnlList.Controls.Add(dgvAppointments)
            Body.Controls.AddRange(New Control() {txtSearch, cboWhen, cboStatus, lblCount, pnlList})

            AddHandler btnNewAppt.Click, Sub(s, e) NewAppointment()
            AddHandler txtSearch.ValueChanged, Sub(s, e)
                                                   tmrSearch.Stop()
                                                   tmrSearch.Start()
                                               End Sub
            AddHandler tmrSearch.Tick, Sub(s, e)
                                           tmrSearch.Stop()
                                           LoadList(SelectedId())
                                       End Sub
            AddHandler cboWhen.SelectionChanged, Sub(s, e) If Not _loading Then LoadList(SelectedId())
            AddHandler cboStatus.SelectionChanged, Sub(s, e) If Not _loading Then LoadList(SelectedId())
            AddHandler dgvAppointments.SelectionChanged, Sub(s, e)
                                                             If _loading Then Return
                                                             ShowSelected()
                                                             If dgvAppointments.Focused AndAlso SelectedId().HasValue Then OpenDetail()
                                                         End Sub
            AddHandler dgvAppointments.CellMouseClick, Sub(s, e) If e.RowIndex >= 0 AndAlso SelectedId().HasValue Then OpenDetail()
            AddHandler dgvAppointments.RowActivated, Sub(s, e) If (_inspector.Detail IsNot Nothing) Then _desk.Run(If(HasAction(AppointmentActions.Edit), AppointmentActions.Edit, AppointmentActions.None), _inspector.Detail)
            AddHandler dgvAppointments.CellFormatting, AddressOf FormatCell
            AddHandler dgvAppointments.CellPainting, AddressOf PaintStatusCell
            AddHandler Body.Resize, Sub(s, e) LayoutBody()
            LoadList(Nothing)
        End Sub

        Private Sub LayoutBody()
            Dim w = Body.ClientSize.Width
            Dim h = txtSearch.Height
            Dim gap = Theme.Dpi(12)
            txtSearch.Bounds = New Rectangle(0, 0, Math.Min(Theme.Dpi(340), w \ 3), h)
            cboWhen.Bounds = New Rectangle(txtSearch.Right + gap, 0, Theme.Dpi(160), h)
            cboStatus.Bounds = New Rectangle(cboWhen.Right + gap, 0, Theme.Dpi(200), h)
            lblCount.Bounds = New Rectangle(cboStatus.Right, 0, Math.Max(0, w - cboStatus.Right), h)
            Dim top = h + Theme.Dpi(16)
            pnlList.Bounds = New Rectangle(0, top, w, Math.Max(0, Body.ClientSize.Height - top))
        End Sub

        Public Overrides Sub FocusSearch()
            txtSearch.SelectAll()
        End Sub

        Public Overrides Sub RefreshView()
            LoadList(SelectedId())
        End Sub

        Public Overrides ReadOnly Property HasSearch As Boolean
            Get
                Return True
            End Get
        End Property

        Protected Overrides ReadOnly Property RefreshOnScheduleChange As Boolean
            Get
                Return True
            End Get
        End Property

        Public Overrides Function TryNewAppointment() As Boolean
            NewAppointment()
            Return True
        End Function

        ' ---------------------------------------------------------------- list
        Private Function SelectedId() As Integer?
            Dim item = TryCast(dgvAppointments.SelectedItem, AppointmentListItem)
            Return If(item Is Nothing, CType(Nothing, Integer?), item.AppointmentId)
        End Function

        Private Sub LoadList(selectId As Integer?)
            Dim period = CType(cboWhen.SelectedValue, AppointmentPeriod)
            Dim statuses = DirectCast(cboStatus.SelectedValue, AppointmentStatus())
            Dim items As List(Of AppointmentListItem) = Nothing
            If Not TryRun(Sub() items = Svc.Appointments.Search(txtSearch.Text, period, statuses), "The appointment list couldn't load.") Then Return
            _loading = True
            Try
                dgvAppointments.Rows.Clear()
                For Each a In items
                    Dim i = dgvAppointments.Rows.Add(
                        a.StartAt.ToString("ddd, MMMM d, yyyy", _en),
                        $"{a.StartAt.ToString("h:mm", _en)}–{a.EndAt.ToString("h:mm tt", _en)}",
                        a.RefCode,
                        a.ClientName,
                        a.PackageName,
                        StatusCodes.Display(a.Status))
                    dgvAppointments.Rows(i).Tag = a
                Next
                Dim q = txtSearch.Text.Trim()
                dgvAppointments.EmptyText = If(q.Length > 0, $"No appointments match ""{q}"" with these filters.",
                                               If(period = AppointmentPeriod.Upcoming AndAlso statuses.Length = 1 AndAlso statuses(0) = AppointmentStatus.Pending,
                                                  "No upcoming appointments. Book one with New appointment (Ctrl+N).",
                                                  "No appointments with these filters."))
                lblCount.Text = If(items.Count = 1, "1 appointment", $"{items.Count:N0} appointments") &
                                If(items.Count >= AppointmentService.ListLimit, " (first 500, refine the filters)", "")
                If selectId.HasValue Then dgvAppointments.SelectWhere(Function(o) DirectCast(o, AppointmentListItem).AppointmentId = selectId.Value)
                If dgvAppointments.CurrentRow Is Nothing AndAlso dgvAppointments.Rows.Count > 0 Then dgvAppointments.CurrentCell = dgvAppointments.Rows(0).Cells(0)
            Finally
                _loading = False
            End Try
            ShowSelected()
        End Sub

        ''' <summary>Selects an appointment, widening the filters when it isn't in the current list.</summary>
        Private Sub RevealAndSelect(id As Integer)
            If dgvAppointments.SelectWhere(Function(o) DirectCast(o, AppointmentListItem).AppointmentId = id) Then Return
            _loading = True
            txtSearch.Text = String.Empty
            cboWhen.SelectValue(AppointmentPeriod.All)
            cboStatus.SelectedIndex = 1
            _loading = False
            tmrSearch.Stop()
            LoadList(id)
        End Sub

        Private Sub FormatCell(sender As Object, e As DataGridViewCellFormattingEventArgs)
            If e.RowIndex < 0 Then Return
            Dim item = TryCast(dgvAppointments.Rows(e.RowIndex).Tag, AppointmentListItem)
            If item Is Nothing Then Return
            If item.Status = AppointmentStatus.Cancelled OrElse item.Status = AppointmentStatus.Rescheduled Then
                e.CellStyle.ForeColor = Theme.Slate
            ElseIf dgvAppointments.Columns(e.ColumnIndex).Name = "client" Then
                e.CellStyle.Font = Theme.BodyBold
            End If
        End Sub

        Private Sub PaintStatusCell(sender As Object, e As DataGridViewCellPaintingEventArgs)
            If e.RowIndex < 0 OrElse dgvAppointments.Columns(e.ColumnIndex).Name <> "status" Then Return
            Dim item = TryCast(dgvAppointments.Rows(e.RowIndex).Tag, AppointmentListItem)
            If item Is Nothing Then Return
            Dim selected = (e.State And DataGridViewElementStates.Selected) <> 0
            e.PaintBackground(e.CellBounds, selected)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            Dim w = LsPill.StatusWidth(item.Status)
            Dim h = Theme.Dpi(24)
            LsPill.DrawStatus(g, New RectangleF(e.CellBounds.Left + Theme.Dpi(12), e.CellBounds.Top + (e.CellBounds.Height - h) / 2.0F, w, h), item.Status)
            e.Handled = True
        End Sub

        Private Sub ShowSelected()
            Dim id = SelectedId()
            If Not id.HasValue Then
                _inspector.ShowDetail(Nothing, AppointmentActions.None)
                CloseDetail()
                Return
            End If
            Dim d As AppointmentDetail = Nothing
            If TryRun(Sub() d = Svc.Appointments.GetDetail(id.Value), "The appointment's details couldn't load.") Then
                _inspector.ShowDetail(d, Svc.Appointments.AllowedActions(d))
            End If
        End Sub

        Private Function HasAction(a As AppointmentActions) As Boolean
            Return (Svc.Appointments.AllowedActions(_inspector.Detail) And a) = a
        End Function

        ' ---------------------------------------------------------------- actions
        ''' <summary>Opens the booking drawer (header button and Ctrl+N).</summary>
        Public Sub NewAppointment()
            _desk.NewAppointment()
        End Sub

        Private Sub AfterChange(id As Integer)
            LoadList(id)
            RevealAndSelect(id)
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then
                tmrSearch.Dispose()
                _inspector.Dispose()
                _desk.Dispose()
            End If
            MyBase.Dispose(disposing)
        End Sub

    End Class

End Namespace
