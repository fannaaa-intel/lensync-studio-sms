Option Strict On
Option Explicit On
Option Infer On

Namespace Kit

    ''' <summary>
    ''' A setting row with a switch on the right: title, one line of explanation, and the state in words beside the
    ''' switch. A click or Space only asks (<see cref="ToggleRequested"/>); the host sets <see cref="Checked"/> once the
    ''' change has really happened, so a refused change never looks done.
    ''' </summary>
    Public Class LsToggle
        Inherits Control

        Private _checked As Boolean
        Private _hover As Boolean
        Private _detail As String = String.Empty

        Public Event ToggleRequested As EventHandler

        Public Sub New()
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or
                     ControlStyles.UserPaint Or ControlStyles.Selectable Or ControlStyles.StandardClick, True)
            SetStyle(ControlStyles.StandardDoubleClick, False)
            Cursor = Cursors.Hand
            TabStop = True
            AccessibleRole = AccessibleRole.CheckButton
            Size = Theme.Dpi(320, 72)
        End Sub

        Public Property Checked As Boolean
            Get
                Return _checked
            End Get
            Set(value As Boolean)
                _checked = value
                Invalidate()
            End Set
        End Property

        ''' <summary>The line under the title.</summary>
        Public Property Detail As String
            Get
                Return _detail
            End Get
            Set(value As String)
                _detail = If(value, String.Empty)
                Invalidate()
            End Set
        End Property

        Protected Overrides Sub OnTextChanged(e As EventArgs)
            AccessibleName = Text
            Invalidate()
            MyBase.OnTextChanged(e)
        End Sub

        Protected Overrides Sub OnClick(e As EventArgs)
            MyBase.OnClick(e)
            If Enabled Then RaiseEvent ToggleRequested(Me, EventArgs.Empty)
        End Sub

        Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
            MyBase.OnMouseDown(e)
            Focus()
        End Sub

        Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
            MyBase.OnKeyDown(e)
            If e.KeyCode <> Keys.Space Then Return
            e.Handled = True
            RaiseEvent ToggleRequested(Me, EventArgs.Empty)
        End Sub

        Protected Overrides Sub OnMouseEnter(e As EventArgs)
            _hover = True
            Invalidate()
            MyBase.OnMouseEnter(e)
        End Sub

        Protected Overrides Sub OnMouseLeave(e As EventArgs)
            _hover = False
            Invalidate()
            MyBase.OnMouseLeave(e)
        End Sub

        Protected Overrides Sub OnGotFocus(e As EventArgs)
            Invalidate()
            MyBase.OnGotFocus(e)
        End Sub

        Protected Overrides Sub OnLostFocus(e As EventArgs)
            Invalidate()
            MyBase.OnLostFocus(e)
        End Sub

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            g.Clear(If(Parent IsNot Nothing, Parent.BackColor, Theme.White))
            Dim r As New RectangleF(1, 1, Width - 3, Height - 3)
            Dim radius = Theme.DpiF(Theme.RadiusSmall)
            Gfx.FillRounded(g, Theme.Snow, r, radius)
            Gfx.DrawRounded(g, If(Focused, Theme.GoldDeep, If(_hover, Theme.Slate, Theme.Mist)), r, radius, Theme.DpiF(If(Focused, 1.5F, 1.0F)))

            ' The switch: knob right on navy = on, knob left on an outlined track = off; the word says it too.
            Dim tw = Theme.Dpi(44), th = Theme.Dpi(24), pad = Theme.Dpi(16)
            Dim track As New RectangleF(Width - pad - tw, (Height - th) / 2.0F, tw, th)
            Dim knob = th - Theme.DpiF(8)
            If _checked Then
                Gfx.FillRounded(g, Theme.Ink, track, th / 2.0F)
            Else
                Gfx.FillRounded(g, Theme.White, track, th / 2.0F)
                Gfx.DrawRounded(g, Theme.Slate, track, th / 2.0F, Theme.DpiF(1.5F))
            End If
            Using b As New SolidBrush(If(_checked, Theme.White, Theme.Slate))
                g.FillEllipse(b, If(_checked, track.Right - knob - Theme.DpiF(4), track.X + Theme.DpiF(4)), track.Y + Theme.DpiF(4), knob, knob)
            End Using
            Dim word = If(_checked, "On", "Off")
            Dim ww = Theme.Dpi(30)
            Gfx.Text(g, word, Theme.Label, Theme.Ink, New Rectangle(CInt(track.X) - ww - Theme.Dpi(6), 0, ww, Height), TextFormatFlags.Right Or TextFormatFlags.VerticalCenter)

            Dim textW = CInt(track.X) - ww - Theme.Dpi(14) - pad
            Gfx.Text(g, Text, Theme.BodyBold, Theme.Ink, New Rectangle(pad, Theme.Dpi(8), textW, Theme.Dpi(22)))
            Gfx.Paragraph(g, _detail, Theme.Hint, Theme.Slate, New Rectangle(pad, Theme.Dpi(31), textW, Height - Theme.Dpi(34)))
        End Sub

    End Class

End Namespace
