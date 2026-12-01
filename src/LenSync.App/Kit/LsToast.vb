Option Strict On
Option Explicit On
Option Infer On

Namespace Kit

    Public Enum LsToastKind
        Info
        Success
        Warning
    End Enum

    ''' <summary>
    ''' Non-blocking Ink card that slides up in the owner window's bottom-right corner and fades out.
    ''' It never takes focus, so typing carries on.
    ''' </summary>
    Public NotInheritable Class LsToast
        Inherits Form

        Private Shared _current As LsToast

        Private ReadOnly _message As String
        Private ReadOnly _kind As LsToastKind
        Private ReadOnly _timer As New Timer()
        Private ReadOnly _start As DateTime = DateTime.Now
        Private ReadOnly _restY As Integer
        Private Const SlideMs As Integer = 180
        Private Const FadeMs As Integer = 220

        Private Sub New(owner As Form, message As String, kind As LsToastKind)
            _message = message
            _kind = kind
            FormBorderStyle = FormBorderStyle.None
            ShowInTaskbar = False
            StartPosition = FormStartPosition.Manual
            BackColor = Theme.Ink
            AutoScaleMode = AutoScaleMode.None
            DoubleBuffered = True
            Opacity = 0
            Dim textW = Theme.Dpi(300)
            Dim th = Gfx.MeasureParagraph(message, Theme.Body, textW).Height
            ClientSize = New Size(textW + Theme.Dpi(68), Math.Max(Theme.Dpi(52), th + Theme.Dpi(32)))
            Dim area = owner.RectangleToScreen(owner.ClientRectangle)
            _restY = area.Bottom - Height - Theme.Dpi(Theme.StatusBarHeight + 20)
            Location = New Point(area.Right - Width - Theme.Dpi(24), _restY + Theme.Dpi(16))
            _timer.Interval = Theme.FrameMs
            AddHandler _timer.Tick, AddressOf Tick
            AddHandler Click, Sub(s, e) Close()
        End Sub

        Protected Overrides ReadOnly Property ShowWithoutActivation As Boolean
            Get
                Return True
            End Get
        End Property

        ''' <summary>Shows a toast over <paramref name="owner"/>, replacing any toast already showing.</summary>
        Public Shared Sub Pop(owner As Form, message As String, Optional kind As LsToastKind = LsToastKind.Info)
            If owner Is Nothing OrElse owner.IsDisposed OrElse Not owner.Visible Then Return
            If _current IsNot Nothing AndAlso Not _current.IsDisposed Then _current.Close()
            _current = New LsToast(owner, message, kind)
            _current.Show(owner)
            _current._timer.Start()
        End Sub

        Private Sub Tick(sender As Object, e As EventArgs)
            Dim ms = (DateTime.Now - _start).TotalMilliseconds
            If ms < SlideMs Then
                Dim t = Theme.EaseOut(ms / SlideMs)
                Opacity = t
                Top = _restY + CInt(Theme.Dpi(16) * (1 - t))
            ElseIf ms < SlideMs + Theme.ToastVisibleMs Then
                Opacity = 1
                Top = _restY
            ElseIf ms < SlideMs + Theme.ToastVisibleMs + FadeMs Then
                Opacity = 1 - (ms - SlideMs - Theme.ToastVisibleMs) / FadeMs
            Else
                _timer.Stop()
                Close()
            End If
        End Sub

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            Dim glyph = If(_kind = LsToastKind.Success, Glyphs.Completed, If(_kind = LsToastKind.Warning, Glyphs.Warning, Glyphs.Info))
            Gfx.Glyph(g, glyph, 12.0F, Color.White, New Rectangle(Theme.Dpi(16), 0, Theme.Dpi(24), ClientSize.Height))
            Dim textW = ClientSize.Width - Theme.Dpi(68)
            Dim th = Gfx.MeasureParagraph(_message, Theme.Body, textW).Height
            Gfx.Paragraph(g, _message, Theme.Body, Color.White, New Rectangle(Theme.Dpi(52), (ClientSize.Height - th) \ 2, textW, th))
            Using p As New Pen(Theme.Charcoal, 1)
                g.DrawRectangle(p, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1)
            End Using
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then _timer.Dispose()
            MyBase.Dispose(disposing)
        End Sub

    End Class

End Namespace
