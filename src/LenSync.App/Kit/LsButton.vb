Option Strict On
Option Explicit On
Option Infer On

Imports System.ComponentModel

Namespace Kit

    Public Enum LsButtonKind
        ''' <summary>Gold fill, navy text: the one main action on a screen (works on white and on navy).</summary>
        Primary
        ''' <summary>White fill, grey outline.</summary>
        Secondary
        ''' <summary>Text only; hover shows a light fill.</summary>
        Ghost
        ''' <summary>For use on the dark top strip and brand panel: outline in light grey, white text.</summary>
        OnDark
    End Enum

    ''' <summary>Owner-drawn button with hover/press shading, optional glyph and a busy state.</summary>
    Public Class LsButton
        Inherits Control
        Implements IButtonControl

        Private _kind As LsButtonKind = LsButtonKind.Primary
        Private _glyph As String = String.Empty
        Private _glyphAfter As Boolean
        Private _hover As Boolean
        Private _pressed As Boolean
        Private _busy As Boolean
        Private _busyText As String = String.Empty
        Private _idleText As String = String.Empty
        Private _isDefault As Boolean
        ' Hover fades in and out instead of snapping (0 = resting, 1 = fully hovered).
        Private _hoverT As Single
        Private ReadOnly _fade As New Timer With {.Interval = Theme.FrameMs}
        Private _fadeLast As DateTime

        Public Sub New()
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or
                     ControlStyles.UserPaint Or ControlStyles.SupportsTransparentBackColor Or ControlStyles.Selectable Or
                     ControlStyles.StandardClick, True)
            BackColor = Color.Transparent
            Font = Theme.Button
            Cursor = Cursors.Hand
            Size = Theme.Dpi(Theme.ButtonMinWidth, Theme.ButtonHeight)
            TabStop = True
            AddHandler _fade.Tick, AddressOf FadeTick
        End Sub

        Private Sub StartFade()
            If _fade.Enabled Then Return
            _fadeLast = DateTime.Now
            _fade.Start()
        End Sub

        Private Sub FadeTick(sender As Object, e As EventArgs)
            Dim now = DateTime.Now
            Dim stepT = CSng((now - _fadeLast).TotalMilliseconds / Theme.HoverMs)
            _fadeLast = now
            Dim target = If(_hover, 1.0F, 0.0F)
            If _hoverT < target Then _hoverT = Math.Min(target, _hoverT + stepT) Else _hoverT = Math.Max(target, _hoverT - stepT)
            If _hoverT = target Then _fade.Stop()
            Invalidate()
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then _fade.Dispose()
            MyBase.Dispose(disposing)
        End Sub

        <DefaultValue(LsButtonKind.Primary)>
        Public Property Kind As LsButtonKind
            Get
                Return _kind
            End Get
            Set(value As LsButtonKind)
                _kind = value
                Invalidate()
            End Set
        End Property

        ''' <summary>Optional Segoe MDL2 glyph shown before the text (or after, see <see cref="GlyphAfter"/>).</summary>
        Public Property Glyph As String
            Get
                Return _glyph
            End Get
            Set(value As String)
                _glyph = If(value, String.Empty)
                Invalidate()
            End Set
        End Property

        Public Property GlyphAfter As Boolean
            Get
                Return _glyphAfter
            End Get
            Set(value As Boolean)
                _glyphAfter = value
                Invalidate()
            End Set
        End Property

        Public Property DialogResult As DialogResult Implements IButtonControl.DialogResult

        ''' <summary>Shows <paramref name="text"/> and ignores clicks until set back to False.</summary>
        Public Sub SetBusy(busy As Boolean, Optional text As String = Nothing)
            If busy = _busy Then Return
            _busy = busy
            If busy Then
                _idleText = Me.Text
                _busyText = If(text, Me.Text)
                Me.Text = _busyText
                Cursor = Cursors.WaitCursor
            Else
                Me.Text = _idleText
                Cursor = Cursors.Hand
            End If
            Invalidate()
        End Sub

        Public ReadOnly Property IsBusy As Boolean
            Get
                Return _busy
            End Get
        End Property

        ''' <summary>Width that fits the text and glyph, at least <see cref="Theme.ButtonMinWidth"/>.</summary>
        Public Function PreferredWidth() As Integer
            ' While busy, size for the normal label so the button doesn't shrink to fit "Testing…".
            Dim label = If(_busy, _idleText, Text)
            Dim w = Gfx.MeasureLine(label, Font).Width + Theme.Dpi(36)
            If _glyph.Length > 0 Then w += Theme.Dpi(24)
            Return Math.Max(w, Theme.Dpi(Theme.ButtonMinWidth))
        End Function

        Public Sub NotifyDefault(value As Boolean) Implements IButtonControl.NotifyDefault
            _isDefault = value
            Invalidate()
        End Sub

        Public Sub PerformClick() Implements IButtonControl.PerformClick
            If CanSelect AndAlso Not _busy Then OnClick(EventArgs.Empty)
        End Sub

        Protected Overrides Sub OnClick(e As EventArgs)
            If _busy OrElse Not Enabled Then Return
            Dim f = FindForm()
            If f IsNot Nothing AndAlso DialogResult <> DialogResult.None Then f.DialogResult = DialogResult
            MyBase.OnClick(e)
        End Sub

        Protected Overrides Sub OnMouseEnter(e As EventArgs)
            _hover = True
            StartFade()
            MyBase.OnMouseEnter(e)
        End Sub

        Protected Overrides Sub OnMouseLeave(e As EventArgs)
            _hover = False
            _pressed = False
            StartFade()
            MyBase.OnMouseLeave(e)
        End Sub

        Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
            If e.Button = MouseButtons.Left Then
                _pressed = True
                Focus()
                Invalidate()
            End If
            MyBase.OnMouseDown(e)
        End Sub

        Protected Overrides Sub OnMouseUp(e As MouseEventArgs)
            _pressed = False
            Invalidate()
            MyBase.OnMouseUp(e)
        End Sub

        Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
            If e.KeyCode = Keys.Space OrElse e.KeyCode = Keys.Enter Then
                PerformClick()
                e.Handled = True
            End If
            MyBase.OnKeyDown(e)
        End Sub

        Protected Overrides Function IsInputKey(keyData As Keys) As Boolean
            If keyData = Keys.Enter Then Return True
            Return MyBase.IsInputKey(keyData)
        End Function

        Protected Overrides Sub OnEnabledChanged(e As EventArgs)
            Cursor = If(Enabled, Cursors.Hand, Cursors.Default)
            Invalidate()
            MyBase.OnEnabledChanged(e)
        End Sub

        Protected Overrides Sub OnGotFocus(e As EventArgs)
            Invalidate()
            MyBase.OnGotFocus(e)
        End Sub

        Protected Overrides Sub OnLostFocus(e As EventArgs)
            Invalidate()
            MyBase.OnLostFocus(e)
        End Sub

        Protected Overrides Sub OnTextChanged(e As EventArgs)
            Invalidate()
            MyBase.OnTextChanged(e)
        End Sub

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            Dim r As New RectangleF(0, 0, Width, Height)
            Dim radius = Theme.DpiF(Theme.RadiusSmall)
            Dim t = CDbl(_hoverT)

            Dim fill As Color, border As Color, fore As Color
            Select Case _kind
                Case LsButtonKind.Primary
                    fill = If(_pressed, Theme.GoldPressed, Theme.Blend(Theme.Gold, Theme.GoldHover, t))
                    border = fill
                    fore = Theme.Ink
                Case LsButtonKind.Secondary
                    fill = If(_pressed, Theme.MistPressed, Theme.Blend(Theme.White, Theme.SnowHover, t))
                    border = If(Focused, Theme.Ink, Theme.Blend(Theme.Mist, Theme.Slate, t))
                    fore = Theme.Ink
                Case LsButtonKind.Ghost
                    fill = If(_pressed, Theme.MistPressed, Color.FromArgb(CInt(255 * t), Theme.SnowHover))
                    border = Color.Transparent
                    fore = Theme.Ink
                Case Else
                    fill = If(_pressed, Theme.InkPressed, Color.FromArgb(CInt(255 * t), Theme.InkRaised))
                    border = Theme.Blend(Theme.GlassLineOnInk, Color.White, t)
                    fore = Color.White
            End Select
            If Not Enabled Then
                Select Case _kind
                    Case LsButtonKind.Primary
                        fill = Theme.Mist : border = Theme.Mist : fore = Theme.Silver
                    Case LsButtonKind.OnDark
                        fill = Color.Transparent : border = Theme.InkLine : fore = Theme.Slate
                    Case Else
                        border = If(_kind = LsButtonKind.Ghost, Color.Transparent, Theme.Mist) : fore = Theme.Silver
                        fill = If(_kind = LsButtonKind.Ghost, Color.Transparent, Theme.White)
                End Select
            End If

            If _kind = LsButtonKind.Primary AndAlso Enabled Then
                ' A soft gold-tinted glow under the main action that grows on hover.
                Dim lift = Theme.DpiF(2) + Theme.DpiF(2) * _hoverT
                Dim body As New RectangleF(r.X + lift, r.Y + lift, r.Width - lift * 2, r.Height - lift * 2)
                Gfx.FillRounded(g, Color.FromArgb(CInt(40 + 40 * _hoverT), Theme.GoldDeep), New RectangleF(body.X, body.Y + Theme.DpiF(2), body.Width, body.Height), radius)
                Gfx.FillGradient(g, New RectangleF(r.X, r.Y, r.Width, r.Height - Theme.DpiF(2)), radius, Theme.Blend(fill, Color.White, 0.12), fill)
            ElseIf fill.A > 0 Then
                Gfx.FillRounded(g, fill, r, radius)
            End If
            If border.A > 0 AndAlso border <> fill AndAlso _kind <> LsButtonKind.Primary Then Gfx.DrawRounded(g, border, r, radius, Theme.DpiF(1))
            If Focused AndAlso ShowFocusCues AndAlso Enabled Then
                Dim ring As New RectangleF(Theme.DpiF(3), Theme.DpiF(3), Width - Theme.DpiF(6), Height - Theme.DpiF(6))
                Gfx.DrawRounded(g, If(_kind = LsButtonKind.OnDark, Color.White, Theme.Ink), ring, radius - Theme.DpiF(2), Theme.DpiF(1), dashed:=True)
            End If

            ' Content: glyph + text, centered as one group.
            Dim textSize = Gfx.MeasureLine(Text, Font)
            Dim glyphW = If(_glyph.Length > 0, Theme.Dpi(16), 0)
            Dim gap = If(_glyph.Length > 0 AndAlso Text.Length > 0, Theme.Dpi(8), 0)
            Dim total = glyphW + gap + textSize.Width
            Dim x = Math.Max(Theme.Dpi(8), (Width - total) \ 2)
            Dim textX = If(_glyphAfter, x, x + glyphW + gap)
            Dim glyphX = If(_glyphAfter, x + textSize.Width + gap, x)
            If _glyph.Length > 0 Then Gfx.Glyph(g, _glyph, 10.0F, fore, New Rectangle(glyphX, 0, glyphW, Height))
            Gfx.Text(g, Text, Font, fore, New Rectangle(textX, 0, Math.Min(textSize.Width + 2, Width - textX), Height))
        End Sub

    End Class

End Namespace
