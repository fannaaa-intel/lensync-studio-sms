Option Strict On
Option Explicit On
Option Infer On

Namespace Kit

    ''' <summary>
    ''' Slide-in panel from the right edge of a host control: header (title, subtitle, close), scrolling body,
    ''' footer for actions. The CRUD pattern of PLAN.md §8.2 (list + drawer); Esc closes it.
    ''' </summary>
    Public Class LsDrawer
        Inherits Panel

        Private ReadOnly _header As New Panel()
        Private ReadOnly _body As New Panel()
        Private ReadOnly _footer As New Panel()
        Private ReadOnly _btnClose As New LsButton()
        Private ReadOnly _anim As New Timer()
        Private _title As String = String.Empty
        Private _subtitle As String = String.Empty
        Private _host As Control
        Private _opening As Boolean
        Private _animStart As DateTime

        Public Event DrawerClosed As EventHandler

        Public Sub New()
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw, True)
            BackColor = Theme.White
            Width = Theme.Dpi(440)
            Padding = New Padding(Theme.Dpi(1), 0, 0, 0)   ' room for the left hairline

            _header.Dock = DockStyle.Top
            _header.Height = Theme.Dpi(76)
            _header.BackColor = Theme.Ink          ' navy title band with a gold rule, like the module pages
            GetType(Control).GetProperty("DoubleBuffered", Reflection.BindingFlags.Instance Or Reflection.BindingFlags.NonPublic).SetValue(_header, True, Nothing)
            AddHandler _header.Paint, AddressOf PaintHeader

            _btnClose.Kind = LsButtonKind.OnDark
            _btnClose.Glyph = Glyphs.Close
            _btnClose.Text = String.Empty
            _btnClose.Size = Theme.Dpi(36, 36)
            _btnClose.Anchor = AnchorStyles.Top Or AnchorStyles.Right
            AddHandler _btnClose.Click, Sub(s, e) CloseDrawer()
            _header.Controls.Add(_btnClose)

            _footer.Dock = DockStyle.Bottom
            _footer.Height = Theme.Dpi(72)
            _footer.BackColor = Theme.White
            _footer.Padding = New Padding(Theme.Dpi(Theme.Pad), Theme.Dpi(16), Theme.Dpi(Theme.Pad), Theme.Dpi(16))
            AddHandler _footer.Paint, Sub(s, e)
                                          Using p As New Pen(Theme.Mist, 1)
                                              e.Graphics.DrawLine(p, 0, 0, _footer.Width, 0)
                                          End Using
                                      End Sub

            _body.Dock = DockStyle.Fill
            _body.AutoScroll = True
            _body.BackColor = Theme.White
            _body.Padding = New Padding(Theme.Dpi(Theme.Pad), Theme.Dpi(8), Theme.Dpi(Theme.Pad), Theme.Dpi(Theme.Pad))

            Controls.Add(_body)
            Controls.Add(_footer)
            Controls.Add(_header)

            _anim.Interval = Theme.FrameMs
            AddHandler _anim.Tick, AddressOf AnimTick
        End Sub

        Public Property Title As String
            Get
                Return _title
            End Get
            Set(value As String)
                _title = If(value, String.Empty)
                _header.Invalidate()
            End Set
        End Property

        Public Property Subtitle As String
            Get
                Return _subtitle
            End Get
            Set(value As String)
                _subtitle = If(value, String.Empty)
                _header.Invalidate()
            End Set
        End Property

        Public ReadOnly Property Body As Panel
            Get
                Return _body
            End Get
        End Property

        Public ReadOnly Property Footer As Panel
            Get
                Return _footer
            End Get
        End Property

        Public ReadOnly Property IsOpen As Boolean
            Get
                Return _host IsNot Nothing
            End Get
        End Property

        ''' <summary>Slides the drawer in over the right side of <paramref name="host"/>.</summary>
        Public Sub OpenIn(host As Control)
            If _host IsNot Nothing Then Return
            _host = host
            ' Below the window buttons when the drawer opens under them (v1.6 custom title bar).
            Dim reserve = BorderlessWindow.CaptionReserve(host)
            Height = host.ClientSize.Height - reserve
            Top = reserve
            Left = host.ClientSize.Width
            Anchor = AnchorStyles.Top Or AnchorStyles.Bottom Or AnchorStyles.Right
            host.Controls.Add(Me)
            BringToFront()
            _btnClose.Location = New Point(_header.Width - _btnClose.Width - Theme.Dpi(16), Theme.Dpi(18))
            _opening = True
            _animStart = DateTime.Now
            _anim.Start()
        End Sub

        Public Sub CloseDrawer()
            If _host Is Nothing OrElse (_anim.Enabled AndAlso Not _opening) Then Return
            _opening = False
            _animStart = DateTime.Now
            _anim.Start()
        End Sub

        Private Sub AnimTick(sender As Object, e As EventArgs)
            If _host Is Nothing Then
                _anim.Stop()
                Return
            End If
            Dim dur = If(_opening, Theme.OpenMs, Theme.CloseMs)
            Dim t = Theme.EaseOut((DateTime.Now - _animStart).TotalMilliseconds / dur)
            Dim shown = _host.ClientSize.Width - Width
            Dim hidden = _host.ClientSize.Width
            Left = If(_opening, CInt(hidden + (shown - hidden) * t), CInt(shown + (hidden - shown) * t))
            If t >= 1 Then
                _anim.Stop()
                If Not _opening Then
                    Dim h = _host
                    _host = Nothing
                    h.Controls.Remove(Me)
                    RaiseEvent DrawerClosed(Me, EventArgs.Empty)
                End If
            End If
        End Sub

        Protected Overrides Function ProcessCmdKey(ByRef msg As Message, keyData As Keys) As Boolean
            If keyData = Keys.Escape AndAlso IsOpen Then
                CloseDrawer()
                Return True
            End If
            Return MyBase.ProcessCmdKey(msg, keyData)
        End Function

        Private Sub PaintHeader(sender As Object, e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            Gfx.FillInk(g, New RectangleF(0, 0, _header.Width, _header.Height))
            Gfx.Glow(g, New PointF(_header.Width * 0.85F, -_header.Height * 0.3F), _header.Height * 2.2F, Theme.Gold, 28)
            Dim x = Theme.Dpi(Theme.Pad)
            Dim w = _header.Width - x - Theme.Dpi(64)
            Gfx.Text(g, _title, Theme.TitleSmall, Color.White, New Rectangle(x, Theme.Dpi(16), w, Theme.Dpi(28)))
            If _subtitle.Length > 0 Then Gfx.Text(g, _subtitle, Theme.Small, Theme.OnInkMuted, New Rectangle(x, Theme.Dpi(44), w, Theme.Dpi(20)))
            Dim rule = Theme.Dpi(Theme.AccentRule)
            Using b As New SolidBrush(Theme.Gold)
                g.FillRectangle(b, 0, _header.Height - rule, _header.Width, rule)
            End Using
        End Sub

        Protected Overrides Sub OnPaintBackground(e As PaintEventArgs)
            MyBase.OnPaintBackground(e)
            Using p As New Pen(Theme.Silver, 1)
                e.Graphics.DrawLine(p, 0, 0, 0, Height)
            End Using
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then _anim.Dispose()
            MyBase.Dispose(disposing)
        End Sub

    End Class

End Namespace
