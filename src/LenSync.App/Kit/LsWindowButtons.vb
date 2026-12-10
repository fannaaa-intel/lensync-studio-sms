Option Strict On
Option Explicit On
Option Infer On

Namespace Kit

    ''' <summary>
    ''' Minimize, maximize / restore and close for a <see cref="BorderlessWindow"/> (v1.6 custom title bar). It has no
    ''' bar of its own: it sits at the far right of the screen's existing navy title band (or the white area of the
    ''' entry screens) after a thin divider, with a transparent background so the band shows through.
    ''' Hover: a soft tint on minimize and maximize; the Windows close red with a white glyph on close.
    ''' The maximize glyph follows the window's real state (button, double-click, snap, Win+Up/Down, taskbar).
    ''' </summary>
    Public NotInheritable Class LsWindowButtons
        Inherits Control

        Private Const Minimize As Integer = 0, MaxRestore As Integer = 1, CloseButton As Integer = 2
        Private ReadOnly _window As BorderlessWindow
        Private ReadOnly _tip As New ToolTip With {.InitialDelay = 500, .ReshowDelay = 100}
        Private _hot As Integer = -1
        Private _pressed As Integer = -1
        Private _onDark As Boolean = True

        Public Sub New(window As BorderlessWindow)
            _window = window
            SetStyle(ControlStyles.SupportsTransparentBackColor Or ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or
                     ControlStyles.UserPaint Or ControlStyles.ResizeRedraw, True)
            SetStyle(ControlStyles.Selectable, False)
            TabStop = False
            BackColor = Color.Transparent
            Size = New Size(DividerRoom + ButtonWidth * 3, Theme.Dpi(Theme.CaptionButtonHeight))
            AccessibleName = "Window buttons"
            AddHandler window.WindowStateChanged, AddressOf OnWindowStateChanged
        End Sub

        ''' <summary>True on a navy band (white glyphs), False on white (navy glyphs, light gray hover).</summary>
        Public Property OnDark As Boolean
            Get
                Return _onDark
            End Get
            Set(value As Boolean)
                If _onDark = value Then Return
                _onDark = value
                Invalidate()
            End Set
        End Property

        Private Shared ReadOnly Property ButtonWidth As Integer
            Get
                Return Theme.Dpi(Theme.CaptionButtonWidth)
            End Get
        End Property

        ''' <summary>Room on the left for the thin divider between the band's content and the buttons.</summary>
        Private Shared ReadOnly Property DividerRoom As Integer
            Get
                Return Theme.Dpi(9)
            End Get
        End Property

        Private Function ButtonRect(i As Integer) As Rectangle
            Return New Rectangle(DividerRoom + i * ButtonWidth, 0, ButtonWidth, Height)
        End Function

        Private Function HitButton(p As Point) As Integer
            For i = 0 To 2
                If ButtonRect(i).Contains(p) Then Return i
            Next
            Return -1
        End Function

        Private Sub OnWindowStateChanged(sender As Object, e As EventArgs)
            _hot = -1
            _pressed = -1
            Invalidate()
        End Sub

        Private Function TipFor(i As Integer) As String
            Select Case i
                Case Minimize : Return "Minimize"
                Case MaxRestore : Return If(_window.WindowState = FormWindowState.Maximized, "Restore Down", "Maximize")
                Case CloseButton : Return "Close"
                Case Else : Return String.Empty
            End Select
        End Function

        Protected Overrides Sub OnMouseMove(e As MouseEventArgs)
            MyBase.OnMouseMove(e)
            Dim i = HitButton(e.Location)
            If i = _hot Then Return
            _hot = i
            _tip.SetToolTip(Me, TipFor(i))
            Invalidate()
        End Sub

        Protected Overrides Sub OnMouseLeave(e As EventArgs)
            MyBase.OnMouseLeave(e)
            _hot = -1
            _pressed = -1
            Invalidate()
        End Sub

        Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
            MyBase.OnMouseDown(e)
            If e.Button <> MouseButtons.Left Then Return
            _pressed = HitButton(e.Location)
            If _pressed < 0 Then
                ' The divider gap still drags the window, like the band around it.
                BorderlessWindow.CaptionMouseDown(Me, e)
                Return
            End If
            Invalidate()
        End Sub

        Protected Overrides Sub OnMouseUp(e As MouseEventArgs)
            MyBase.OnMouseUp(e)
            Dim i = HitButton(e.Location)
            Dim was = _pressed
            _pressed = -1
            Invalidate()
            If e.Button <> MouseButtons.Left OrElse i < 0 OrElse i <> was Then Return
            Select Case i
                Case Minimize : _window.WindowState = FormWindowState.Minimized
                Case MaxRestore : _window.ToggleMaximize()
                Case CloseButton : _window.Close()
            End Select
        End Sub

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            MyBase.OnPaint(e)
            Dim g = e.Graphics
            ' Thin divider: separates the band's own actions from the window buttons.
            Dim dh = Theme.Dpi(16)
            Using p As New Pen(If(_onDark, Theme.GlassLineOnInk, Theme.Mist), 1)
                g.DrawLine(p, Theme.Dpi(4), (Height - dh) \ 2, Theme.Dpi(4), (Height + dh) \ 2)
            End Using
            For i = 0 To 2
                Dim r = ButtonRect(i)
                Dim hot = i = _hot, down = i = _pressed AndAlso hot
                Dim glyphColor = If(_onDark, Color.White, Theme.Ink)
                If i = CloseButton AndAlso (hot OrElse down) Then
                    Using b As New SolidBrush(If(down, Theme.CaptionClosePressed, Theme.CaptionCloseHover))
                        g.FillRectangle(b, r)
                    End Using
                    glyphColor = Color.White
                ElseIf hot OrElse down Then
                    Dim fill = If(_onDark, If(down, Theme.CaptionPressedOnInk, Theme.CaptionHoverOnInk),
                                           If(down, Theme.CaptionPressedOnWhite, Theme.CaptionHoverOnWhite))
                    Using b As New SolidBrush(fill)
                        g.FillRectangle(b, r)
                    End Using
                End If
                Gfx.Glyph(g, GlyphFor(i), 7.5F, glyphColor, r)
            Next
        End Sub

        Private Function GlyphFor(i As Integer) As String
            Select Case i
                Case Minimize : Return Glyphs.ChromeMinimize
                Case MaxRestore : Return If(_window.WindowState = FormWindowState.Maximized, Glyphs.ChromeRestore, Glyphs.ChromeMaximize)
                Case Else : Return Glyphs.Close
            End Select
        End Function

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then
                RemoveHandler _window.WindowStateChanged, AddressOf OnWindowStateChanged
                _tip.Dispose()
            End If
            MyBase.Dispose(disposing)
        End Sub

    End Class

End Namespace
