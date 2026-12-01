Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.App.Kit
Imports LenSync.Core.Common

Namespace Views

    ''' <summary>What a not-yet-built module will do, shown in its place (Sprint 1 "empty shell").</summary>
    Public NotInheritable Class ViewInfo
        Public Property Key As String
        Public Property Title As String
        Public Property Subtitle As String
        Public Property Glyph As String
        Public Property Sprint As String
        Public Property Points As String()
    End Class

    ''' <summary>
    ''' Stand-in for a module that arrives in a later sprint: page header plus an empty-state card that
    ''' says what the screen will do and when. Replaced view by view from Sprint 2 on.
    ''' </summary>
    Public NotInheritable Class PlaceholderView
        Inherits UserControl

        Private ReadOnly _info As ViewInfo
        Private ReadOnly crdEmpty As New LsCard With {.Viewfinder = True}

        Public Sub New(info As ViewInfo)
            _info = info
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw, True)
            BackColor = Theme.Snow
            Dock = DockStyle.Fill
            Controls.Add(crdEmpty)
            AddHandler crdEmpty.Paint, AddressOf PaintCard
        End Sub

        Public ReadOnly Property Info As ViewInfo
            Get
                Return _info
            End Get
        End Property

        ''' <summary>Called on F5. Placeholders have nothing to reload.</summary>
        Public Sub RefreshView()
            Invalidate(True)
        End Sub

        Private ReadOnly Property Gutter As Integer
            Get
                Return Theme.Dpi(32)
            End Get
        End Property

        Protected Overrides Sub OnLayout(e As LayoutEventArgs)
            MyBase.OnLayout(e)
            Dim top = Theme.Dpi(104)
            Dim w = Math.Min(Theme.Dpi(640), Width - Gutter * 2)
            Dim h = Math.Min(Theme.Dpi(380), Math.Max(Theme.Dpi(300), Height - top - Gutter))
            crdEmpty.Bounds = New Rectangle((Width - w) \ 2, top + Math.Max(0, (Height - top - h) \ 3), w, h)
        End Sub

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            MyBase.OnPaint(e)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            Dim x = Gutter
            Gfx.Text(g, _info.Title, Theme.Title, Theme.Ink, New Rectangle(x, Theme.Dpi(28), Width - x * 2, Theme.Dpi(36)))
            Gfx.Text(g, _info.Subtitle, Theme.Small, Theme.Slate, New Rectangle(x, Theme.Dpi(64), Width - x * 2, Theme.Dpi(20)))
            Dim today = Clock.Now.ToString(Theme.LongDateFormat)
            Gfx.Text(g, today, Theme.Small, Theme.Slate, New Rectangle(x, Theme.Dpi(36), Width - x * 2, Theme.Dpi(24)), TextFormatFlags.Right Or TextFormatFlags.VerticalCenter)
            Using p As New Pen(Theme.Mist, 1)
                g.DrawLine(p, x, Theme.Dpi(92), Width - x, Theme.Dpi(92))
            End Using
        End Sub

        Private Sub PaintCard(sender As Object, e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            Dim w = crdEmpty.Width
            Dim cx = w \ 2
            Dim d = Theme.Dpi(64)
            Dim y = Theme.Dpi(40)
            Dim circle As New Rectangle(cx - d \ 2, y, d, d)
            Using p As New Pen(Theme.Ink, Theme.DpiF(1.5F))
                g.DrawEllipse(p, circle.X, circle.Y, circle.Width - 1, circle.Height - 1)
            End Using
            Gfx.Glyph(g, _info.Glyph, 20.0F, Theme.Ink, circle)
            y += d + Theme.Dpi(18)
            Gfx.Text(g, _info.Sprint.ToUpperInvariant(), Theme.Caption, Theme.Slate, New Rectangle(0, y, w, Theme.Dpi(18)), TextFormatFlags.HorizontalCenter)
            y += Theme.Dpi(24)
            Gfx.Text(g, _info.Title & " is on its way", Theme.TitleSmall, Theme.Ink, New Rectangle(0, y, w, Theme.Dpi(28)), TextFormatFlags.HorizontalCenter)
            y += Theme.Dpi(40)
            Dim listW = Math.Min(Theme.Dpi(440), w - Theme.Dpi(64))
            Dim lx = (w - listW) \ 2
            For Each pt In _info.Points
                Dim ph = Gfx.MeasureParagraph(pt, Theme.Body, listW - Theme.Dpi(22)).Height
                Gfx.Glyph(g, Glyphs.Check, 8.0F, Theme.Slate, New Rectangle(lx, y, Theme.Dpi(14), Theme.Dpi(20)))
                Gfx.Paragraph(g, pt, Theme.Body, Theme.Charcoal, New Rectangle(lx + Theme.Dpi(22), y, listW - Theme.Dpi(22), ph))
                y += ph + Theme.Dpi(8)
            Next
        End Sub

    End Class

End Namespace
