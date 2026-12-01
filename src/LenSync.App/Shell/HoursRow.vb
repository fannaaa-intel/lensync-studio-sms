Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.App.Kit
Imports LenSync.Core.Models

Namespace Shell

    ''' <summary>One weekday in the hours step: day name · opens · to · closes · Closed. Times in 30-minute steps.</summary>
    Public NotInheritable Class HoursRow
        Inherits Panel

        Private ReadOnly _weekday As Integer
        Private ReadOnly lblDay As New LsText With {.Font = Theme.BodyBold, .ForeColor = Theme.Ink, .TextAlign = ContentAlignment.MiddleLeft}
        Private ReadOnly cboOpens As New LsSelect()
        Private ReadOnly lblTo As New LsText With {.Text = "to", .ForeColor = Theme.Slate, .TextAlign = ContentAlignment.MiddleCenter}
        Private ReadOnly cboCloses As New LsSelect()
        Private ReadOnly chkClosed As New LsCheck With {.Text = "Closed"}
        Private ReadOnly lblClosedNote As New LsText With {.Text = "Closed all day", .ForeColor = Theme.Slate, .TextAlign = ContentAlignment.MiddleLeft, .Visible = False}
        Private _error As Boolean

        Public Event Changed As EventHandler

        Public Sub New(hour As BusinessHour)
            _weekday = hour.Weekday
            BackColor = Theme.White
            Height = Theme.Dpi(50)
            lblDay.Text = hour.DayName
            FillTimes(cboOpens)
            FillTimes(cboCloses)
            cboOpens.SelectValue(hour.OpensAt)
            cboCloses.SelectValue(hour.ClosesAt)
            If cboOpens.SelectedIndex < 0 Then cboOpens.SelectValue(New TimeSpan(9, 0, 0))
            If cboCloses.SelectedIndex < 0 Then cboCloses.SelectValue(New TimeSpan(18, 0, 0))
            chkClosed.Checked = hour.IsClosed
            Controls.AddRange(New Control() {lblDay, cboOpens, lblTo, cboCloses, lblClosedNote, chkClosed})
            AddHandler cboOpens.SelectionChanged, AddressOf AnyChanged
            AddHandler cboCloses.SelectionChanged, AddressOf AnyChanged
            AddHandler chkClosed.CheckedChanged, AddressOf AnyChanged
            ApplyClosed()
        End Sub

        Private Shared Sub FillTimes(sel As LsSelect)
            Dim t = New TimeSpan(6, 0, 0)
            While t <= New TimeSpan(22, 0, 0)
                sel.Items.Add(New LsSelectItem(DateTime.Today.Add(t).ToString(Theme.TimeFormat), t))
                t = t.Add(TimeSpan.FromMinutes(30))
            End While
        End Sub

        Private Sub AnyChanged(sender As Object, e As EventArgs)
            ApplyClosed()
            SetError(False)
            RaiseEvent Changed(Me, EventArgs.Empty)
        End Sub

        Private Sub ApplyClosed()
            Dim closed = chkClosed.Checked
            cboOpens.Visible = Not closed
            cboCloses.Visible = Not closed
            lblTo.Visible = Not closed
            lblClosedNote.Visible = closed
            lblDay.ForeColor = If(closed, Theme.Slate, Theme.Ink)
            Invalidate()
        End Sub

        ''' <summary>Marks the row as wrong (heavy left bar) until the next change.</summary>
        Public Sub SetError(value As Boolean)
            _error = value
            Invalidate()
        End Sub

        Public Function Value() As BusinessHour
            Return New BusinessHour(_weekday,
                                    If(cboOpens.SelectedValue Is Nothing, TimeSpan.Zero, CType(cboOpens.SelectedValue, TimeSpan)),
                                    If(cboCloses.SelectedValue Is Nothing, TimeSpan.Zero, CType(cboCloses.SelectedValue, TimeSpan)),
                                    chkClosed.Checked)
        End Function

        Public ReadOnly Property Weekday As Integer
            Get
                Return _weekday
            End Get
        End Property

        Protected Overrides Sub OnLayout(e As LayoutEventArgs)
            MyBase.OnLayout(e)
            Dim h = Height
            Dim selH = Theme.Dpi(Theme.InputHeight)
            Dim y = (h - selH) \ 2
            Dim x = Theme.Dpi(12)
            lblDay.Bounds = New Rectangle(x, 0, Theme.Dpi(110), h)
            x += Theme.Dpi(116)
            Dim chkW = Theme.Dpi(96)
            Dim selW = Math.Max(Theme.Dpi(100), (Width - x - chkW - Theme.Dpi(40)) \ 2)
            cboOpens.Bounds = New Rectangle(x, y, selW, selH)
            lblTo.Bounds = New Rectangle(x + selW, 0, Theme.Dpi(32), h)
            cboCloses.Bounds = New Rectangle(x + selW + Theme.Dpi(32), y, selW, selH)
            lblClosedNote.Bounds = New Rectangle(x, 0, selW * 2 + Theme.Dpi(32), h)
            chkClosed.Bounds = New Rectangle(Width - chkW, Theme.Dpi(6), chkW, h - Theme.Dpi(12))   ' keeps the row divider visible
        End Sub

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            MyBase.OnPaint(e)
            Using p As New Pen(Theme.Mist, 1)
                e.Graphics.DrawLine(p, 0, Height - 1, Width, Height - 1)
            End Using
            If _error Then
                Using b As New SolidBrush(Theme.Ink)
                    e.Graphics.FillRectangle(b, 0, Theme.Dpi(8), Theme.Dpi(4), Height - Theme.Dpi(16))
                End Using
            End If
        End Sub

    End Class

End Namespace
