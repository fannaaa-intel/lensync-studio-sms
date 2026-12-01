Option Strict On
Option Explicit On
Option Infer On

Namespace Kit

    ''' <summary>Underlined text action ("Connection settings"). Keyboard-focusable; Enter or Space clicks it.</summary>
    Public Class LsLink
        Inherits Control

        Private _hover As Boolean
        Private _glyph As String = String.Empty
        Private _onDark As Boolean

        Public Sub New()
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or
                     ControlStyles.UserPaint Or ControlStyles.Selectable Or ControlStyles.StandardClick, True)
            Font = Theme.Small
            Cursor = Cursors.Hand
            TabStop = True
            Height = Theme.Dpi(24)
        End Sub

        Public Property Glyph As String
            Get
                Return _glyph
            End Get
            Set(value As String)
                _glyph = If(value, String.Empty)
                FitWidth()
            End Set
        End Property

        Public Property OnDark As Boolean
            Get
                Return _onDark
            End Get
            Set(value As Boolean)
                _onDark = value
                Invalidate()
            End Set
        End Property

        Protected Overrides Sub OnTextChanged(e As EventArgs)
            MyBase.OnTextChanged(e)
            FitWidth()
        End Sub

        Private Sub FitWidth()
            Width = Gfx.MeasureLine(Text, Font).Width + Theme.Dpi(6) + If(_glyph.Length > 0, Theme.Dpi(22), 0)
            Invalidate()
        End Sub

        Protected Overrides Sub OnMouseEnter(e As EventArgs)
            _hover = True
            Invalidate()
            MyBase.OnMouseEnter(e)
        End Sub

        Protected Overrides Sub OnMouseLeave(e As EventArgs)
            _hover = False
            Invalidate()
            MyBase.OnMouseLeave(e)
        End Sub

        Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
            MyBase.OnKeyDown(e)
            If e.KeyCode = Keys.Enter OrElse e.KeyCode = Keys.Space Then
                OnClick(EventArgs.Empty)
                e.Handled = True
            End If
        End Sub

        Protected Overrides Function IsInputKey(keyData As Keys) As Boolean
            Return keyData = Keys.Enter OrElse MyBase.IsInputKey(keyData)
        End Function

        Protected Overrides Sub OnGotFocus(e As EventArgs)
            Invalidate()
            MyBase.OnGotFocus(e)
        End Sub

        Protected Overrides Sub OnLostFocus(e As EventArgs)
            Invalidate()
            MyBase.OnLostFocus(e)
        End Sub

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Dim g = e.Graphics
            g.Clear(If(Parent IsNot Nothing, Parent.BackColor, Theme.White))
            Dim fore = If(_onDark, If(_hover, Color.White, Theme.OnInkMuted), If(_hover, Theme.Ink, Theme.Charcoal))
            Dim x = 0
            If _glyph.Length > 0 Then
                Gfx.Glyph(g, _glyph, 9.0F, fore, New Rectangle(0, 0, Theme.Dpi(18), Height))
                x = Theme.Dpi(22)
            End If
            Using f As New Font(Font, FontStyle.Underline)
                Gfx.Text(g, Text, f, fore, New Rectangle(x, 0, Width - x, Height))
            End Using
            If Focused AndAlso ShowFocusCues Then
                Using p As New Pen(fore, 1) With {.DashStyle = Drawing2D.DashStyle.Dot}
                    g.DrawRectangle(p, 0, 0, Width - 1, Height - 1)
                End Using
            End If
        End Sub

    End Class

End Namespace
