Option Strict On
Option Explicit On
Option Infer On

Imports System.ComponentModel

Namespace Kit

    ''' <summary>Owner-drawn check box: a square that fills Ink with a white check when on.</summary>
    <DefaultEvent("CheckedChanged")>
    Public Class LsCheck
        Inherits Control

        Private _checked As Boolean
        Private _hover As Boolean

        Public Event CheckedChanged As EventHandler

        Public Sub New()
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or
                     ControlStyles.UserPaint Or ControlStyles.Selectable Or ControlStyles.StandardClick, True)
            Font = Theme.Body
            Cursor = Cursors.Hand
            TabStop = True
            Size = Theme.Dpi(120, 28)
        End Sub

        Public Property Checked As Boolean
            Get
                Return _checked
            End Get
            Set(value As Boolean)
                If value = _checked Then Return
                _checked = value
                Invalidate()
                RaiseEvent CheckedChanged(Me, EventArgs.Empty)
            End Set
        End Property

        Protected Overrides Sub OnClick(e As EventArgs)
            MyBase.OnClick(e)
            If Enabled Then Checked = Not Checked
        End Sub

        Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
            MyBase.OnMouseDown(e)
            Focus()
        End Sub

        Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
            MyBase.OnKeyDown(e)
            If e.KeyCode = Keys.Space Then
                Checked = Not Checked
                e.Handled = True
            End If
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
            g.Clear(If(Parent IsNot Nothing, Parent.BackColor, Theme.White))
            Dim s = Theme.Dpi(18)
            Dim box As New Rectangle(0, (Height - s) \ 2, s, s)
            If _checked Then
                Gfx.FillRounded(g, If(Enabled, Theme.Ink, Theme.Silver), box, Theme.DpiF(4))
                Gfx.Glyph(g, Glyphs.Check, 8.0F, Color.White, box)
            Else
                Gfx.FillRounded(g, Theme.White, box, Theme.DpiF(4))
                Gfx.DrawRounded(g, If(_hover OrElse Focused, Theme.Ink, Theme.Silver), box, Theme.DpiF(4), Theme.DpiF(1.5F))
            End If
            Dim tr As New Rectangle(s + Theme.Dpi(8), 0, Width - s - Theme.Dpi(8), Height)
            Gfx.Text(g, Text, Font, If(Enabled, Theme.Ink, Theme.Silver), tr)
            If Focused AndAlso ShowFocusCues Then
                Using p As New Pen(Theme.Ink, 1) With {.DashStyle = Drawing2D.DashStyle.Dot}
                    Dim tw = Math.Min(Gfx.MeasureLine(Text, Font).Width + 4, tr.Width)
                    g.DrawRectangle(p, tr.X - 2, 2, tw, Height - 5)
                End Using
            End If
        End Sub

    End Class

End Namespace
