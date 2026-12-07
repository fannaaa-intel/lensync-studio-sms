Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.App.Kit
Imports LenSync.Core.Models

Namespace Shell

    ''' <summary>Signed-in user on the top strip: initials disc, name, role and a chevron. Click opens My account.</summary>
    Public NotInheritable Class UserChip
        Inherits Control

        Private ReadOnly _user As SessionUser
        Private _hover As Boolean

        Public Sub New(user As SessionUser)
            _user = user
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or
                     ControlStyles.UserPaint Or ControlStyles.Selectable Or ControlStyles.StandardClick Or ControlStyles.SupportsTransparentBackColor, True)
            BackColor = Color.Transparent   ' the top strip's gradient shows through
            Cursor = Cursors.Hand
            TabStop = True
            Dim nameW = Math.Max(Gfx.MeasureLine(user.FullName, Theme.Label).Width, Gfx.MeasureLine(user.RoleName, Theme.Hint).Width)
            Size = New Size(Theme.Dpi(36 + 10 + 28 + 12) + Math.Min(nameW, Theme.Dpi(180)), Theme.Dpi(44))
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

        Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
            MyBase.OnKeyDown(e)
            If e.KeyCode = Keys.Enter OrElse e.KeyCode = Keys.Space Then OnClick(EventArgs.Empty)
        End Sub

        Protected Overrides Function IsInputKey(keyData As Keys) As Boolean
            Return keyData = Keys.Enter OrElse MyBase.IsInputKey(keyData)
        End Function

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
            If BackColor.A = 255 Then g.Clear(BackColor)
            Dim chip As New RectangleF(0, 0, Width - 1, Height - 1)
            If _hover OrElse Focused Then
                Gfx.FillRounded(g, Theme.InkRaised, chip, Height / 2.0F)
            Else
                Gfx.Glass(g, chip, Height / 2.0F)
            End If
            Dim d = Theme.Dpi(34)
            Dim disc As New Rectangle(Theme.Dpi(5), (Height - d) \ 2, d, d)
            Gfx.FillGradient(g, disc, d / 2.0F, Theme.GoldHover, Theme.Gold)
            Gfx.Text(g, _user.Initials, Theme.Caption, Theme.Ink, disc, TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter)
            Dim tx = disc.Right + Theme.Dpi(10)
            Dim tw = Width - tx - Theme.Dpi(28)
            Gfx.Text(g, _user.FullName, Theme.Label, Color.White, New Rectangle(tx, Theme.Dpi(4), tw, Theme.Dpi(20)))
            Gfx.Text(g, _user.RoleName, Theme.Hint, Theme.OnInkMuted, New Rectangle(tx, Theme.Dpi(22), tw, Theme.Dpi(18)))
            Gfx.Glyph(g, Glyphs.ChevronDown, 8.0F, Theme.OnInkMuted, New Rectangle(Width - Theme.Dpi(24), 0, Theme.Dpi(18), Height))
        End Sub

    End Class

End Namespace
