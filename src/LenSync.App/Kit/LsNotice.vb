Option Strict On
Option Explicit On
Option Infer On

Namespace Kit

    Public Enum LsNoticeKind
        Info
        Success
        Warning
        [Error]
    End Enum

    ''' <summary>
    ''' Inline message box inside a form (connection result, login lockout...). Kind is shown by glyph, border
    ''' weight and fill: Error = Ink border 2 px, Warning = Ink border 1 px, Success = Ink fill, Info = grey.
    ''' Height follows the text.
    ''' </summary>
    Public Class LsNotice
        Inherits Control

        Private _kind As LsNoticeKind = LsNoticeKind.Info
        Private _title As String = String.Empty

        Public Sub New()
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or ControlStyles.UserPaint, True)
            Font = Theme.Small
            Visible = False
        End Sub

        Public Property Kind As LsNoticeKind
            Get
                Return _kind
            End Get
            Set(value As LsNoticeKind)
                _kind = value
                Invalidate()
            End Set
        End Property

        Public Property Title As String
            Get
                Return _title
            End Get
            Set(value As String)
                _title = If(value, String.Empty)
                FitHeight()
            End Set
        End Property

        ''' <summary>Shows the notice with a bold first line and an optional detail paragraph.</summary>
        Public Sub ShowMessage(kind As LsNoticeKind, title As String, Optional detail As String = Nothing)
            _kind = kind
            _title = If(title, String.Empty)
            Text = If(detail, String.Empty)
            FitHeight()
            Visible = True
            Invalidate()
        End Sub

        Public Sub HideMessage()
            Visible = False
        End Sub

        Protected Overrides Sub OnTextChanged(e As EventArgs)
            MyBase.OnTextChanged(e)
            FitHeight()
        End Sub

        Protected Overrides Sub OnSizeChanged(e As EventArgs)
            MyBase.OnSizeChanged(e)
            FitHeight()
        End Sub

        Private ReadOnly Property TextWidth As Integer
            Get
                Return Math.Max(Theme.Dpi(40), Width - Theme.Dpi(56))
            End Get
        End Property

        Private _fitting As Boolean

        Private Sub FitHeight()
            If _fitting Then Return
            _fitting = True
            Try
                Dim h = Theme.Dpi(14)
                If _title.Length > 0 Then h += Gfx.MeasureParagraph(_title, Theme.Label, TextWidth).Height
                If Text.Length > 0 Then h += Theme.Dpi(4) + Gfx.MeasureParagraph(Text, Theme.Small, TextWidth).Height
                h += Theme.Dpi(14)
                If Height <> h Then Height = h
                Invalidate()
            Finally
                _fitting = False
            End Try
        End Sub

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            g.Clear(If(Parent IsNot Nothing, Parent.BackColor, Theme.White))
            Dim r As New RectangleF(0, 0, Width, Height)
            Dim radius = Theme.DpiF(Theme.RadiusSmall)
            Dim fore = Theme.Ink
            Dim glyph As String
            Select Case _kind
                Case LsNoticeKind.Error
                    Gfx.FillRounded(g, Theme.White, r, radius)
                    Gfx.DrawRounded(g, Theme.Ink, r, radius, Theme.DpiF(2))
                    glyph = Glyphs.ErrorBadge
                Case LsNoticeKind.Warning
                    Gfx.FillRounded(g, Theme.Snow, r, radius)
                    Gfx.DrawRounded(g, Theme.Ink, r, radius, Theme.DpiF(1))
                    glyph = Glyphs.Warning
                Case LsNoticeKind.Success
                    Gfx.FillRounded(g, Theme.Ink, r, radius)
                    fore = Color.White
                    glyph = Glyphs.Completed
                Case Else
                    Gfx.FillRounded(g, Theme.Snow, r, radius)
                    Gfx.DrawRounded(g, Theme.Mist, r, radius, Theme.DpiF(1))
                    glyph = Glyphs.Info
            End Select
            Gfx.Glyph(g, glyph, 11.0F, fore, New Rectangle(Theme.Dpi(12), Theme.Dpi(12), Theme.Dpi(22), Theme.Dpi(22)))
            Dim y = Theme.Dpi(14)
            Dim x = Theme.Dpi(44)
            If _title.Length > 0 Then
                Dim th = Gfx.MeasureParagraph(_title, Theme.Label, TextWidth).Height
                Gfx.Paragraph(g, _title, Theme.Label, fore, New Rectangle(x, y, TextWidth, th))
                y += th + Theme.Dpi(4)
            End If
            If Text.Length > 0 Then
                Dim dh = Gfx.MeasureParagraph(Text, Theme.Small, TextWidth).Height
                Gfx.Paragraph(g, Text, Theme.Small, If(_kind = LsNoticeKind.Success, Theme.Mist, Theme.Charcoal), New Rectangle(x, y, TextWidth, dh))
            End If
        End Sub

    End Class

End Namespace
