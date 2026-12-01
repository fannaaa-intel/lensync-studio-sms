Option Strict On
Option Explicit On
Option Infer On

Imports System.ComponentModel

Namespace Kit

    ''' <summary>
    ''' Underline tabs for a page (Services: Packages | Add-ons, Settings sections). The active tab is Ink with a
    ''' 3 px bar; an optional count shows in a small outlined pill. Left/Right move when focused.
    ''' </summary>
    <DefaultEvent("SelectedChanged")>
    Public Class LsTabs
        Inherits Control

        Private Class TabItem
            Public Key As String
            Public Text As String
            Public Count As Integer?
            Public Bounds As Rectangle
        End Class

        Private ReadOnly _tabs As New List(Of TabItem)
        Private _selected As Integer = -1
        Private _hover As Integer = -1

        Public Event SelectedChanged As EventHandler

        Public Sub New()
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or
                     ControlStyles.UserPaint Or ControlStyles.Selectable, True)
            Font = Theme.BodyBold
            TabStop = True
            Height = Theme.Dpi(44)
        End Sub

        Public Sub AddTab(key As String, text As String, Optional count As Integer? = Nothing)
            _tabs.Add(New TabItem With {.Key = key, .Text = text, .Count = count})
            LayoutTabs()
        End Sub

        Public Sub SetCount(key As String, count As Integer?)
            Dim t = _tabs.FirstOrDefault(Function(x) x.Key = key)
            If t Is Nothing Then Return
            t.Count = count
            LayoutTabs()
        End Sub

        Public ReadOnly Property SelectedKey As String
            Get
                Return If(_selected >= 0, _tabs(_selected).Key, Nothing)
            End Get
        End Property

        Public Sub SelectKey(key As String)
            SelectIndex(_tabs.FindIndex(Function(t) t.Key = key))
        End Sub

        Public Sub SelectIndex(i As Integer)
            If i < 0 OrElse i >= _tabs.Count OrElse i = _selected Then Return
            _selected = i
            Invalidate()
            RaiseEvent SelectedChanged(Me, EventArgs.Empty)
        End Sub

        Private Sub LayoutTabs()
            Dim x = 0
            For Each t In _tabs
                Dim w = Gfx.MeasureLine(t.Text, Font).Width + Theme.Dpi(28)
                If t.Count.HasValue Then w += Gfx.MeasureLine(t.Count.Value.ToString(), Theme.Caption).Width + Theme.Dpi(22)
                t.Bounds = New Rectangle(x, 0, w, Height)
                x += w + Theme.Dpi(4)
            Next
            Invalidate()
        End Sub

        Protected Overrides Sub OnSizeChanged(e As EventArgs)
            MyBase.OnSizeChanged(e)
            LayoutTabs()
        End Sub

        Protected Overrides Sub OnMouseMove(e As MouseEventArgs)
            MyBase.OnMouseMove(e)
            Dim i = _tabs.FindIndex(Function(t) t.Bounds.Contains(e.Location))
            If i <> _hover Then
                _hover = i
                Cursor = If(i >= 0, Cursors.Hand, Cursors.Default)
                Invalidate()
            End If
        End Sub

        Protected Overrides Sub OnMouseLeave(e As EventArgs)
            MyBase.OnMouseLeave(e)
            _hover = -1
            Invalidate()
        End Sub

        Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
            MyBase.OnMouseDown(e)
            Dim i = _tabs.FindIndex(Function(t) t.Bounds.Contains(e.Location))
            If i >= 0 Then SelectIndex(i)
        End Sub

        Protected Overrides Function IsInputKey(keyData As Keys) As Boolean
            Return keyData = Keys.Left OrElse keyData = Keys.Right OrElse MyBase.IsInputKey(keyData)
        End Function

        Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
            MyBase.OnKeyDown(e)
            If e.KeyCode = Keys.Right Then SelectIndex(Math.Min(_tabs.Count - 1, _selected + 1))
            If e.KeyCode = Keys.Left Then SelectIndex(Math.Max(0, _selected - 1))
        End Sub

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
            Gfx.HighQuality(g)
            g.Clear(If(Parent IsNot Nothing, Parent.BackColor, Theme.Snow))
            Using p As New Pen(Theme.Mist, 1)
                g.DrawLine(p, 0, Height - 1, Width, Height - 1)
            End Using
            For i = 0 To _tabs.Count - 1
                Dim t = _tabs(i)
                Dim active = i = _selected
                Dim fore = If(active, Theme.Ink, If(i = _hover, Theme.Charcoal, Theme.Slate))
                Dim textW = Gfx.MeasureLine(t.Text, Font).Width
                Dim x = t.Bounds.Left + Theme.Dpi(14)
                Gfx.Text(g, t.Text, If(active, Theme.BodyBold, Theme.Body), fore, New Rectangle(x, 0, textW + Theme.Dpi(4), Height - Theme.Dpi(4)))
                If t.Count.HasValue Then
                    Dim s = t.Count.Value.ToString()
                    Dim pw = Gfx.MeasureLine(s, Theme.Caption).Width + Theme.Dpi(14)
                    Dim pr As New RectangleF(x + textW + Theme.Dpi(8), (Height - Theme.Dpi(4) - Theme.Dpi(20)) / 2.0F, pw, Theme.Dpi(20))
                    If active Then
                        Gfx.FillRounded(g, Theme.Ink, pr, pr.Height / 2)
                    Else
                        Gfx.DrawRounded(g, Theme.Silver, pr, pr.Height / 2, Theme.DpiF(1))
                    End If
                    Gfx.Text(g, s, Theme.Caption, If(active, Color.White, Theme.Slate), Rectangle.Round(pr), TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter)
                End If
                If active Then
                    Using b As New SolidBrush(Theme.Ink)
                        g.FillRectangle(b, t.Bounds.Left + Theme.Dpi(6), Height - Theme.Dpi(3), t.Bounds.Width - Theme.Dpi(12), Theme.Dpi(3))
                    End Using
                    If Focused AndAlso ShowFocusCues Then
                        Using p As New Pen(Theme.Slate, 1) With {.DashStyle = Drawing2D.DashStyle.Dot}
                            g.DrawRectangle(p, t.Bounds.X + 2, 4, t.Bounds.Width - 5, Height - 12)
                        End Using
                    End If
                End If
            Next
        End Sub

    End Class

End Namespace
