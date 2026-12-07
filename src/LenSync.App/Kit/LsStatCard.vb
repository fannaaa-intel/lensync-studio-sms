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
                v = If(v, String.Empty)
                If v = _value Then Return
                _value = v
                StartCountUp()
                Invalidate()
            End Set
        End Property

        ' ---------------------------------------------------------------- count-up
        ' A number such as "40" or "11%" counts up from zero when it first appears or changes.
        Private ReadOnly _count As New Timer With {.Interval = Theme.FrameMs}
        Private _countStart As DateTime
        Private _countT As Double = 1
        Private _countHooked As Boolean

        Private Sub StartCountUp()
            Dim n As Integer, suffix As String = Nothing
            If Not SplitNumber(_value, n, suffix) OrElse n <= 0 Then
                _countT = 1
                Return
            End If
            If Not _countHooked Then
                AddHandler _count.Tick, Sub(s, e)
                                            _countT = Math.Min(1.0, (DateTime.Now - _countStart).TotalMilliseconds / Theme.CountUpMs)
                                            If _countT >= 1 Then _count.Stop()
                                            Invalidate()
                                        End Sub
                _countHooked = True
            End If
            _countT = 0
            _countStart = DateTime.Now
            _count.Start()
        End Sub

        ''' <summary>"40" → 40 and ""; "11%" → 11 and "%". False for anything else (shown as is).</summary>
        Private Shared Function SplitNumber(s As String, ByRef n As Integer, ByRef suffix As String) As Boolean
            Dim i = 0
            While i < s.Length AndAlso Char.IsDigit(s(i))
                i += 1
            End While
            suffix = s.Substring(i)
            If i = 0 OrElse i > 6 OrElse suffix.Length > 1 Then Return False
            Return Integer.TryParse(s.Substring(0, i), n)
        End Function

        Private Function ShownValue() As String
            If _countT >= 1 Then Return _value
            Dim n As Integer, suffix As String = Nothing
            If Not SplitNumber(_value, n, suffix) Then Return _value
            Return CInt(Math.Round(n * Theme.EaseOut(_countT))).ToString() & suffix
        End Function

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then _count.Dispose()
            MyBase.Dispose(disposing)
        End Sub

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
            ' Navy gradient card with a warm glow in its corner; the glyph sits on a glass chip (a solid gold disc
            ' when the card needs attention). Hover lifts it with brighter navy and viewfinder corners.
            Dim state = g.Save()
            Using clip = Gfx.RoundedRect(r, radius)
                g.SetClip(clip)
                Gfx.FillInk(g, r)
                If _hover Then
                    Using b As New SolidBrush(Color.FromArgb(28, Color.White))
                        g.FillRectangle(b, r)
                    End Using
                End If
                Gfx.Glow(g, New PointF(r.Right - Theme.DpiF(10), r.Bottom), Height * 1.1F, Theme.Gold, If(_emphasis, 60, 34))
                Using p As New Pen(Color.FromArgb(22, Color.White), 1.0F)
                    Dim cr = Height * 0.9F
                    g.DrawEllipse(p, r.Right - cr * 0.7F, r.Top - cr * 0.6F, cr * 1.4F, cr * 1.4F)
                End Using
            End Using
            g.Restore(state)
            If _hover Then Gfx.Viewfinder(g, New RectangleF(Theme.DpiF(6), Theme.DpiF(6), Width - Theme.DpiF(13), Height - Theme.DpiF(13)), Theme.Gold, Theme.DpiF(9), Theme.DpiF(1.5F))

            Dim d = Theme.Dpi(44)
            Dim ring As New Rectangle(Theme.Dpi(18), (Height - d) \ 2, d, d)
            If _emphasis Then
                Gfx.FillGradient(g, ring, Theme.DpiF(12), Theme.GoldHover, Theme.Gold)
                Gfx.Glyph(g, _glyph, 14.0F, Theme.Ink, ring)
            Else
                Gfx.Glass(g, ring, Theme.DpiF(12))
                Gfx.Glyph(g, _glyph, 14.0F, Theme.Gold, ring)
            End If

            Dim tx = ring.Right + Theme.Dpi(16)
            Dim tw = Width - tx - Theme.Dpi(12)
            Dim valueH = Theme.Dpi(36)
            Dim labelH = Theme.Dpi(18)
            Dim noteH = If(_note.Length > 0, Theme.Dpi(16), 0)
            Dim top = (Height - valueH - labelH - noteH) \ 2
            Gfx.Text(g, ShownValue(), Theme.TitleLarge, Color.White, New Rectangle(tx, top, tw, valueH))
            Gfx.Text(g, _label, Theme.Small, Theme.Mist, New Rectangle(tx, top + valueH, tw, labelH))
            If noteH > 0 Then Gfx.Text(g, _note, Theme.Hint, Theme.OnInkMuted, New Rectangle(tx, top + valueH + labelH, tw, noteH))
        End Sub

    End Class

End Namespace
