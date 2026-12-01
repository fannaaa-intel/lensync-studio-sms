Option Strict On
Option Explicit On
Option Infer On

Namespace Kit

    ''' <summary>Label in the kit's fonts. <see cref="Wrap"/> makes it a paragraph that sizes its own height.</summary>
    Public Class LsText
        Inherits Label

        Private _wrap As Boolean

        Public Sub New()
            AutoSize = False
            UseCompatibleTextRendering = False
            UseMnemonic = False
            Font = Theme.Body
            ForeColor = Theme.Charcoal
            BackColor = Color.Transparent
            AutoEllipsis = True
        End Sub

        ''' <summary>Heading text in Ink.</summary>
        Public Shared Function Heading(text As String, Optional font As Font = Nothing) As LsText
            Return New LsText With {.Text = text, .Font = If(font, Theme.Title), .ForeColor = Theme.Ink}
        End Function

        ''' <summary>A wrapping paragraph in grey.</summary>
        Public Shared Function Para(text As String, Optional font As Font = Nothing, Optional color As Color = Nothing) As LsText
            Dim t As New LsText With {.Text = text, .Font = If(font, Theme.Body), .Wrap = True}
            t.ForeColor = If(color.IsEmpty, Theme.Slate, color)
            Return t
        End Function

        Public Property Wrap As Boolean
            Get
                Return _wrap
            End Get
            Set(value As Boolean)
                _wrap = value
                AutoEllipsis = Not value
                FitHeight()
            End Set
        End Property

        ''' <summary>Height needed at the current width (paragraphs) or one line.</summary>
        Public Function NeededHeight() As Integer
            If _wrap Then Return Gfx.MeasureParagraph(Text, Font, Math.Max(1, Width)).Height + Theme.Dpi(2)
            Return Gfx.MeasureLine(If(Text.Length = 0, "X", Text), Font).Height + Theme.Dpi(4)
        End Function

        Private Sub FitHeight()
            Dim h = NeededHeight()
            If Height <> h Then Height = h
        End Sub

        Protected Overrides Sub OnSizeChanged(e As EventArgs)
            MyBase.OnSizeChanged(e)
            If _wrap Then FitHeight()
        End Sub

        Protected Overrides Sub OnTextChanged(e As EventArgs)
            MyBase.OnTextChanged(e)
            FitHeight()
        End Sub

        Protected Overrides Sub OnFontChanged(e As EventArgs)
            MyBase.OnFontChanged(e)
            FitHeight()
        End Sub

    End Class

End Namespace
