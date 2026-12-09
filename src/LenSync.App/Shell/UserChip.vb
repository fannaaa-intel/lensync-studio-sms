Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.App.Kit
Imports LenSync.Core.Models

Namespace Shell

    ''' <summary>
    ''' Signed-in user at the foot of the sidebar: initials disc, name, role and a chevron; only the disc when the
    ''' sidebar is collapsed (<see cref="Compact"/>). Click opens My account. The shell sets the size.
    ''' </summary>
    Public NotInheritable Class UserChip
        Inherits Control

        Private ReadOnly _user As SessionUser
        Private _hover As Boolean
        Private _compact As Boolean

        Public Sub New(user As SessionUser)
            _user = user
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or
                     ControlStyles.UserPaint Or ControlStyles.Selectable Or ControlStyles.StandardClick Or ControlStyles.SupportsTransparentBackColor, True)
            BackColor = Color.Transparent   ' the sidebar's gradient shows through
            Cursor = Cursors.Hand
            TabStop = True
            AccessibleName = $"{user.FullName}, {user.RoleName}. My account"
            Size = New Size(Theme.Dpi(196), Theme.Dpi(52))
        End Sub

        ''' <summary>Initials disc only (collapsed sidebar).</summary>
        Public Property Compact As Boolean
            Get
                Return _compact
            End Get
            Set(value As Boolean)
                If value = _compact Then Return
                _compact = value
                Invalidate()
            End Set
        End Property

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
            Dim d = Theme.Dpi(34)
            If _compact Then
                Dim ring As New RectangleF((Width - d) / 2.0F - Theme.DpiF(5), (Height - d) / 2.0F - Theme.DpiF(5), d + Theme.DpiF(10), d + Theme.DpiF(10))
                If _hover OrElse Focused Then Gfx.FillRounded(g, Theme.InkRaised, ring, ring.Width / 2) Else Gfx.Glass(g, ring, ring.Width / 2)
                Dim cdisc As New Rectangle((Width - d) \ 2, (Height - d) \ 2, d, d)
                Gfx.FillGradient(g, cdisc, d / 2.0F, Theme.GoldHover, Theme.Gold)
                Gfx.Text(g, _user.Initials, Theme.Caption, Theme.Ink, cdisc, TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter)
                Return
            End If
            Dim chip As New RectangleF(0, 0, Width - 1, Height - 1)
            If _hover OrElse Focused Then
                Gfx.FillRounded(g, Theme.InkRaised, chip, Theme.DpiF(Theme.RadiusSmall))
            Else
                Gfx.Glass(g, chip, Theme.DpiF(Theme.RadiusSmall))
            End If
            Dim disc As New Rectangle(Theme.Dpi(9), (Height - d) \ 2, d, d)
            Gfx.FillGradient(g, disc, d / 2.0F, Theme.GoldHover, Theme.Gold)
            Gfx.Text(g, _user.Initials, Theme.Caption, Theme.Ink, disc, TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter)
            Dim tx = disc.Right + Theme.Dpi(10)
            Dim tw = Width - tx - Theme.Dpi(28)
            Const flags As TextFormatFlags = TextFormatFlags.Left Or TextFormatFlags.VerticalCenter Or TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPrefix
            Gfx.Text(g, _user.FullName, Theme.Label, Color.White, New Rectangle(tx, Height \ 2 - Theme.Dpi(19), tw, Theme.Dpi(20)), flags)
            Gfx.Text(g, _user.RoleName, Theme.Hint, Theme.OnInkMuted, New Rectangle(tx, Height \ 2 + Theme.Dpi(1), tw, Theme.Dpi(18)), flags)
            Gfx.Glyph(g, Glyphs.ChevronRight, 8.0F, Theme.OnInkMuted, New Rectangle(Width - Theme.Dpi(26), 0, Theme.Dpi(18), Height))
        End Sub

    End Class

End Namespace
