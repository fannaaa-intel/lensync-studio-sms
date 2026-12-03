Option Strict On
Option Explicit On
Option Infer On

Namespace Kit

    ''' <summary>
    ''' KPI card for the Today board (PLAN.md §6.5): a glyph in a ring, a large number and a label. One hue:
    ''' <see cref="Emphasis"/> fills the ring black (for counts that need action) instead of changing color.
    ''' Clickable when <see cref="Clickable"/> is set.
    ''' </summary>
    Public Class LsStatCard
        Inherits Control

        Private _glyph As String = String.Empty
        Private _value As String = "–"
        Private _label As String = String.Empty
        Private _note As String = String.Empty
        Private _emphasis As Boolean
        Private _clickable As Boolean
        Private _hover As Boolean

        Public Sub New()
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or
                     ControlStyles.UserPaint Or ControlStyles.SupportsTransparentBackColor, True)
            BackColor = Theme.Snow
            Height = Theme.Dpi(84)
        End Sub

        Public Property Glyph As String
            Get
                Return _glyph
            End Get
            Set(value As String)
                _glyph = If(value, String.Empty)
                Invalidate()
            End Set
        End Property

        Public Property Value As String
            Get
                Return _value
            End Get
            Set(v As String)
                _value = If(v, String.Empty)
                Invalidate()
            End Set
        End Property

        Public Property Label As String
            Get
                Return _label
            End Get
            Set(value As String)
                _label = If(value, String.Empty)
                Invalidate()
            End Set
        End Property

        ''' <summary>Small grey line under the label ("today and tomorrow").</summary>
        Public Property Note As String
            Get
                Return _note
            End Get
            Set(value As String)
                _note = If(value, String.Empty)
                Invalidate()
            End Set
        End Property

        ''' <summary>Solid ring (needs attention) instead of an outline.</summary>
        Public Property Emphasis As Boolean
            Get
                Return _emphasis
            End Get
            Set(value As Boolean)
                _emphasis = value
                Invalidate()
            End Set
        End Property

        Public Property Clickable As Boolean
            Get
                Return _clickable
            End Get
            Set(value As Boolean)
                _clickable = value
                Cursor = If(value, Cursors.Hand, Cursors.Default)
            End Set
        End Property

        Protected Overrides Sub OnMouseEnter(e As EventArgs)
            MyBase.OnMouseEnter(e)
            If _clickable Then
                _hover = True
                Invalidate()
            End If
        End Sub

        Protected Overrides Sub OnMouseLeave(e As EventArgs)
            MyBase.OnMouseLeave(e)
            _hover = False
            Invalidate()
        End Sub

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            g.Clear(If(Parent IsNot Nothing, Parent.BackColor, Theme.Snow))
            Dim r As New RectangleF(0, 0, Width - 1, Height - 1)
            Dim radius = Theme.DpiF(Theme.Radius)
            ' Navy card; the glyph disc is gold (filled when the card needs attention, outlined otherwise).
            Gfx.FillRounded(g, If(_hover, Theme.InkRaised, Theme.Ink), r, radius)
            If _hover Then Gfx.Viewfinder(g, New RectangleF(Theme.DpiF(5), Theme.DpiF(5), Width - Theme.DpiF(11), Height - Theme.DpiF(11)), Theme.Gold, Theme.DpiF(9), Theme.DpiF(1.5F))

            Dim d = Theme.Dpi(40)
            Dim ring As New Rectangle(Theme.Dpi(18), (Height - d) \ 2, d, d)
            If _emphasis Then
                Using b As New SolidBrush(Theme.Gold)
                    g.FillEllipse(b, ring)
                End Using
                Gfx.Glyph(g, _glyph, 13.0F, Theme.Ink, ring)
            Else
                Using p As New Pen(Theme.Gold, Theme.DpiF(1.5F))
                    g.DrawEllipse(p, ring.X + 1, ring.Y + 1, ring.Width - 2, ring.Height - 2)
                End Using
                Gfx.Glyph(g, _glyph, 13.0F, Theme.Gold, ring)
            End If

            Dim tx = ring.Right + Theme.Dpi(16)
            Dim tw = Width - tx - Theme.Dpi(12)
            Dim valueH = Theme.Dpi(36)
            Dim labelH = Theme.Dpi(18)
            Dim noteH = If(_note.Length > 0, Theme.Dpi(16), 0)
            Dim top = (Height - valueH - labelH - noteH) \ 2
            Gfx.Text(g, _value, Theme.TitleLarge, Color.White, New Rectangle(tx, top, tw, valueH))
            Gfx.Text(g, _label, Theme.Small, Theme.Mist, New Rectangle(tx, top + valueH, tw, labelH))
            If noteH > 0 Then Gfx.Text(g, _note, Theme.Hint, Theme.OnInkMuted, New Rectangle(tx, top + valueH + labelH, tw, noteH))
        End Sub

    End Class

End Namespace
