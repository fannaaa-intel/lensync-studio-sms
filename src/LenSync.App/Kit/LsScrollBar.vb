Option Strict On
Option Explicit On
Option Infer On

Namespace Kit

    ''' <summary>
    ''' Thin vertical scrollbar in the kit's look: a rounded Silver thumb on a clear track that widens and darkens
    ''' under the mouse. Replaces the grey Windows bar on scrolling pages. Value runs from 0 to Maximum - LargeChange.
    ''' </summary>
    Public NotInheritable Class LsScrollBar
        Inherits Control

        Private _maximum As Integer = 1
        Private _largeChange As Integer = 1
        Private _value As Integer
        Private _hover As Boolean
        Private _dragging As Boolean
        Private _dragStartY As Integer
        Private _dragStartValue As Integer

        Public Event ValueChanged As EventHandler

        Public Sub New()
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.UserPaint Or
                     ControlStyles.ResizeRedraw Or ControlStyles.SupportsTransparentBackColor, True)
            SetStyle(ControlStyles.Selectable, False)
            TabStop = False
            BackColor = Color.Transparent
            Width = Theme.Dpi(14)
        End Sub

        ''' <summary>Full height of the content being scrolled.</summary>
        Public Property Maximum As Integer
            Get
                Return _maximum
            End Get
            Set(v As Integer)
                _maximum = Math.Max(1, v)
                Value = _value
                Invalidate()
            End Set
        End Property

        ''' <summary>Height of the visible part.</summary>
        Public Property LargeChange As Integer
            Get
                Return _largeChange
            End Get
            Set(v As Integer)
                _largeChange = Math.Max(1, v)
                Value = _value
                Invalidate()
            End Set
        End Property

        Public ReadOnly Property MaxValue As Integer
            Get
                Return Math.Max(0, _maximum - _largeChange)
            End Get
        End Property

        Public Property Value As Integer
            Get
                Return _value
            End Get
            Set(v As Integer)
                v = Math.Max(0, Math.Min(MaxValue, v))
                If v = _value Then Return
                _value = v
                Invalidate()
                RaiseEvent ValueChanged(Me, EventArgs.Empty)
            End Set
        End Property

        ''' <summary>True when the content is taller than the visible part.</summary>
        Public ReadOnly Property IsNeeded As Boolean
            Get
                Return _maximum > _largeChange
            End Get
        End Property

        Private Function ThumbRect() As Rectangle
            Dim inset = Theme.Dpi(4)
            Dim track = Math.Max(1, Height - inset * 2)
            Dim h = Math.Max(Theme.Dpi(36), CInt(CLng(track) * _largeChange \ Math.Max(1, _maximum)))
            h = Math.Min(track, h)
            Dim y = inset + If(MaxValue = 0, 0, CInt(CLng(track - h) * _value \ MaxValue))
            Return New Rectangle(0, y, Width, h)
        End Function

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            If Not IsNeeded Then Return
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            Dim active = _hover OrElse _dragging
            Dim bar = Theme.DpiF(If(active, 8.0F, 5.0F))
            Dim t = ThumbRect()
            Dim x = (Width - bar) / 2.0F
            If active Then
                ' A faint rail shows where the thumb can go.
                Gfx.FillRounded(g, Theme.Mist, New RectangleF(x, Theme.Dpi(4), bar, Height - Theme.Dpi(8)), bar / 2)
            End If
            Gfx.FillRounded(g, If(_dragging, Theme.Slate, If(_hover, Theme.Silver, Theme.Blend(Theme.Silver, Theme.Snow, 0.25))),
                            New RectangleF(x, t.Y, bar, t.Height), bar / 2)
        End Sub

        Protected Overrides Sub OnMouseEnter(e As EventArgs)
            MyBase.OnMouseEnter(e)
            _hover = True
            Invalidate()
        End Sub

        Protected Overrides Sub OnMouseLeave(e As EventArgs)
            MyBase.OnMouseLeave(e)
            _hover = False
            Invalidate()
        End Sub

        Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
            MyBase.OnMouseDown(e)
            If e.Button <> MouseButtons.Left OrElse Not IsNeeded Then Return
            Dim t = ThumbRect()
            If e.Y < t.Top Then
                Value -= _largeChange
            ElseIf e.Y > t.Bottom Then
                Value += _largeChange
            Else
                _dragging = True
                _dragStartY = e.Y
                _dragStartValue = _value
                Capture = True
                Invalidate()
            End If
        End Sub

        Protected Overrides Sub OnMouseMove(e As MouseEventArgs)
            MyBase.OnMouseMove(e)
            If Not _dragging Then Return
            Dim t = ThumbRect()
            Dim room = Math.Max(1, Height - Theme.Dpi(8) - t.Height)
            Value = _dragStartValue + CInt(CLng(e.Y - _dragStartY) * MaxValue \ room)
        End Sub

        Protected Overrides Sub OnMouseUp(e As MouseEventArgs)
            MyBase.OnMouseUp(e)
            If Not _dragging Then Return
            _dragging = False
            Capture = False
            Invalidate()
        End Sub

    End Class

End Namespace
