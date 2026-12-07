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
        Private _nativeRound As Boolean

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
            ClientSize = New Size(textW + Theme.Dpi(76), Math.Max(Theme.Dpi(60), th + Theme.Dpi(36)))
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

        Protected Overrides Sub OnHandleCreated(e As EventArgs)
            MyBase.OnHandleCreated(e)
            _nativeRound = Gfx.RoundWindow(Me, Theme.Dpi(Theme.RadiusSmall))
        End Sub

        Protected Overrides Sub OnPaintBackground(e As PaintEventArgs)
            Gfx.FillInk(e.Graphics, New RectangleF(0, 0, ClientSize.Width, ClientSize.Height))
        End Sub

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            Dim w = ClientSize.Width, h = ClientSize.Height
            ' Gold left edge: the toast is the newest thing on screen, so it carries the focus accent.
            Using b As New SolidBrush(Theme.Gold)
                g.FillRectangle(b, 0, 0, Theme.Dpi(4), h)
            End Using
            Dim glyph = If(_kind = LsToastKind.Success, Glyphs.Completed, If(_kind = LsToastKind.Warning, Glyphs.Warning, Glyphs.Info))
            Dim chip As New Rectangle(Theme.Dpi(18), (h - Theme.Dpi(32)) \ 2, Theme.Dpi(32), Theme.Dpi(32))
            Gfx.Glass(g, chip, chip.Width / 2.0F)
            Gfx.Glyph(g, glyph, 11.0F, Color.White, chip)
            Dim textW = w - Theme.Dpi(76)
            Dim th = Gfx.MeasureParagraph(_message, Theme.Body, textW).Height
            Gfx.Paragraph(g, _message, Theme.Body, Color.White, New Rectangle(Theme.Dpi(62), (h - th) \ 2, textW, th))
            If Not _nativeRound Then Gfx.DrawRounded(g, Theme.InkLift, New RectangleF(0, 0, w, h), Theme.DpiF(Theme.RadiusSmall))
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then _timer.Dispose()
            MyBase.Dispose(disposing)
        End Sub

    End Class

End Namespace
