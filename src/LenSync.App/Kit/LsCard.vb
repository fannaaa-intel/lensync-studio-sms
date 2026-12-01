Option Strict On
Option Explicit On
Option Infer On

Namespace Kit

    ''' <summary>
    ''' White rounded card with a hairline border and soft shadow. <see cref="Viewfinder"/> adds the brand's
    ''' corner brackets (used for the focused card or an empty-state panel).
    ''' </summary>
    Public Class LsCard
        Inherits Panel

        Private _viewfinder As Boolean
        Private _shadow As Boolean = True

        Public Sub New()
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or ControlStyles.UserPaint, True)
            BackColor = Theme.White
            Padding = New Padding(Theme.Dpi(Theme.Pad))
        End Sub

        Public Property Viewfinder As Boolean
            Get
                Return _viewfinder
            End Get
            Set(value As Boolean)
                _viewfinder = value
                Invalidate()
            End Set
        End Property

        Public Property HasShadow As Boolean
            Get
                Return _shadow
            End Get
            Set(value As Boolean)
                _shadow = value
                Invalidate()
            End Set
        End Property

        Protected Overrides Sub OnPaintBackground(e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            g.Clear(If(Parent IsNot Nothing, Parent.BackColor, Theme.Snow))
            Dim inset = If(_shadow, Theme.DpiF(4), 0)
            Dim r As New RectangleF(inset, 0, Width - inset * 2, Height - inset * 2)
            If _shadow Then Gfx.Shadow(g, r, Theme.DpiF(Theme.Radius), 4)
            Gfx.FillRounded(g, Theme.White, r, Theme.DpiF(Theme.Radius))
            Gfx.DrawRounded(g, Theme.Mist, r, Theme.DpiF(Theme.Radius), Theme.DpiF(1))
            If _viewfinder Then
                Dim m = Theme.DpiF(8)
                Gfx.Viewfinder(g, New RectangleF(r.X + m, r.Y + m, r.Width - m * 2, r.Height - m * 2), Theme.Silver, Theme.DpiF(12), Theme.DpiF(1.5F))
            End If
        End Sub

        Private _heading As String = String.Empty

        ''' <summary>Optional title drawn at the top with a divider under it. Content should start at <see cref="ContentTop"/>.</summary>
        Public Property Heading As String
            Get
                Return _heading
            End Get
            Set(value As String)
                _heading = If(value, String.Empty)
                Invalidate()
            End Set
        End Property

        Public ReadOnly Property ContentTop As Integer
            Get
                Return If(_heading.Length > 0, Theme.Dpi(64), Theme.Dpi(Theme.Pad))
            End Get
        End Property

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            ' The card itself is drawn in OnPaintBackground; this raises Paint so owners can draw content on top.
            Gfx.HighQuality(e.Graphics)
            If _heading.Length > 0 Then
                Gfx.Text(e.Graphics, _heading, Theme.TitleSmall, Theme.Ink, New Rectangle(Theme.Dpi(Theme.Pad), Theme.Dpi(16), Width - Theme.Dpi(Theme.Pad * 2), Theme.Dpi(30)))
                Using p As New Pen(Theme.Mist, 1)
                    e.Graphics.DrawLine(p, Theme.Dpi(1), Theme.Dpi(54), Width - Theme.Dpi(2), Theme.Dpi(54))
                End Using
            End If
            MyBase.OnPaint(e)
        End Sub

    End Class

End Namespace
