Option Strict On
Option Explicit On
Option Infer On

Namespace Kit

    ''' <summary>
    ''' Vertical step list for the dark brand panel (setup wizard). Done steps show a check, the current step
    ''' is a white disc with a highlighted row, later steps are outlined numbers.
    ''' </summary>
    Public Class LsSteps
        Inherits Control

        Private ReadOnly _steps As New List(Of String)
        Private _current As Integer

        Public Sub New()
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or ControlStyles.UserPaint Or ControlStyles.SupportsTransparentBackColor, True)
            BackColor = Color.Transparent   ' sits on the brand panel's gradient
            Font = Theme.Body
        End Sub

        Public Sub SetSteps(ParamArray names As String())
            _steps.Clear()
            _steps.AddRange(names)
            Height = RowHeight * _steps.Count
            Invalidate()
        End Sub

        Public Property Current As Integer
            Get
                Return _current
            End Get
            Set(value As Integer)
                _current = value
                Invalidate()
            End Set
        End Property

        Private ReadOnly Property RowHeight As Integer
            Get
                Return Theme.Dpi(52)
            End Get
        End Property

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            If BackColor.A = 255 Then g.Clear(BackColor)
            For i = 0 To _steps.Count - 1
                Dim row As New Rectangle(0, i * RowHeight, Width, RowHeight - Theme.Dpi(4))
                Dim isCurrent = i = _current
                Dim isDone = i < _current
                If isCurrent Then Gfx.FillRounded(g, Theme.InkRaised, row, Theme.DpiF(Theme.RadiusSmall))
                Dim d = Theme.Dpi(26)
                Dim disc As New Rectangle(row.Left + Theme.Dpi(12), row.Top + (row.Height - d) \ 2, d, d)
                If isCurrent Then
                    Using b As New SolidBrush(Theme.Gold)
                        g.FillEllipse(b, disc)
                    End Using
                    Gfx.Text(g, (i + 1).ToString(), Theme.Caption, Theme.Ink, disc, TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter)
                ElseIf isDone Then
                    Using b As New SolidBrush(Theme.Charcoal)
                        g.FillEllipse(b, disc)
                    End Using
                    Gfx.Glyph(g, Glyphs.Check, 8.0F, Color.White, disc)
                Else
                    Using p As New Pen(Theme.Slate, Theme.DpiF(1.25F))
                        g.DrawEllipse(p, disc.X, disc.Y, disc.Width - 1, disc.Height - 1)
                    End Using
                    Gfx.Text(g, (i + 1).ToString(), Theme.Caption, Theme.OnInkMuted, disc, TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter)
                End If
                Dim tr As New Rectangle(disc.Right + Theme.Dpi(14), row.Top, row.Width - disc.Right - Theme.Dpi(20), row.Height)
                Gfx.Text(g, _steps(i), If(isCurrent, Theme.BodyBold, Theme.Body), If(isCurrent, Color.White, If(isDone, Theme.Mist, Theme.OnInkMuted)), tr)
            Next
        End Sub

    End Class

End Namespace
