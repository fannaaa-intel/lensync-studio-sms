Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.Core.Models

Namespace Kit

    Public Enum LsPillStyle
        ''' <summary>Solid Ink, white text.</summary>
        Filled
        ''' <summary>Ink outline, Ink text.</summary>
        Outline
        ''' <summary>Grey fill, grey text.</summary>
        Muted
        ''' <summary>Dashed outline, grey text.</summary>
        Dashed
        ''' <summary>Grey outline, struck-through text.</summary>
        Struck
    End Enum

    ''' <summary>
    ''' Small rounded status label. In monochrome, status is told apart by fill, outline, dash, strike and glyph
    ''' (PLAN.md §7 Interaction capability: never by color alone).
    ''' </summary>
    Public Class LsPill
        Inherits Control

        Private _style As LsPillStyle = LsPillStyle.Outline
        Private _glyph As String = String.Empty

        Public Sub New()
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or ControlStyles.UserPaint, True)
            Font = Theme.Caption
            Height = Theme.Dpi(24)
        End Sub

        Public Property PillStyle As LsPillStyle
            Get
                Return _style
            End Get
            Set(value As LsPillStyle)
                _style = value
                Invalidate()
            End Set
        End Property

        Public Property Glyph As String
            Get
                Return _glyph
            End Get
            Set(value As String)
                _glyph = If(value, String.Empty)
                FitWidth()
            End Set
        End Property

        ''' <summary>Sets text, glyph and style for an appointment status.</summary>
        Public Sub ShowStatus(status As AppointmentStatus)
            _style = StyleOf(status)
            _glyph = GlyphOf(status)
            Text = StatusCodes.Display(status)
            FitWidth()
        End Sub

        ''' <summary>Monochrome look of each status: fill, outline, dash or strike, plus a glyph.</summary>
        Public Shared Function StyleOf(status As AppointmentStatus) As LsPillStyle
            Select Case status
                Case AppointmentStatus.Pending : Return LsPillStyle.Outline
                Case AppointmentStatus.Confirmed, AppointmentStatus.CheckedIn : Return LsPillStyle.Filled
                Case AppointmentStatus.Completed : Return LsPillStyle.Muted
                Case AppointmentStatus.Cancelled : Return LsPillStyle.Struck
                Case Else : Return LsPillStyle.Dashed
            End Select
        End Function

        Public Shared Function GlyphOf(status As AppointmentStatus) As String
            Select Case status
                Case AppointmentStatus.Pending : Return Glyphs.Clock
                Case AppointmentStatus.Confirmed : Return Glyphs.Check
                Case AppointmentStatus.CheckedIn : Return Glyphs.Contact
                Case AppointmentStatus.Completed : Return Glyphs.Completed
                Case AppointmentStatus.Cancelled : Return Glyphs.Cancel
                Case Else : Return Glyphs.Refresh
            End Select
        End Function

        ''' <summary>Width a status pill needs.</summary>
        Public Shared Function StatusWidth(status As AppointmentStatus) As Integer
            Return Gfx.MeasureLine(StatusCodes.Display(status), Theme.Caption).Width + Theme.Dpi(38)
        End Function

        ''' <summary>Paints a status pill into <paramref name="r"/> (grid cells and inspectors use this too).</summary>
        Public Shared Sub DrawStatus(g As Graphics, r As RectangleF, status As AppointmentStatus, Optional onInk As Boolean = False)
            Draw(g, r, StyleOf(status), GlyphOf(status), StatusCodes.Display(status), onInk)
        End Sub

        ''' <summary>Paints a pill shape with text. <paramref name="onInk"/> inverts it for a selected (black) grid row.</summary>
        Public Shared Sub Draw(g As Graphics, r As RectangleF, style As LsPillStyle, glyph As String, text As String, Optional onInk As Boolean = False)
            Dim radius = r.Height / 2.0F
            Dim fore As Color
            Select Case style
                Case LsPillStyle.Filled
                    Gfx.FillRounded(g, If(onInk, Color.White, Theme.Ink), r, radius) : fore = If(onInk, Theme.Ink, Color.White)
                Case LsPillStyle.Outline
                    If Not onInk Then Gfx.FillRounded(g, Theme.White, r, radius)
                    Gfx.DrawRounded(g, If(onInk, Color.White, Theme.Ink), r, radius, Theme.DpiF(1.25F)) : fore = If(onInk, Color.White, Theme.Ink)
                Case LsPillStyle.Muted
                    Gfx.FillRounded(g, If(onInk, Theme.Charcoal, Theme.Mist), r, radius) : fore = If(onInk, Theme.Mist, Theme.Charcoal)
                Case LsPillStyle.Dashed
                    Gfx.DrawRounded(g, If(onInk, Theme.Silver, Theme.Slate), r, radius, Theme.DpiF(1.25F), dashed:=True) : fore = If(onInk, Theme.Mist, Theme.Slate)
                Case Else
                    Gfx.DrawRounded(g, Theme.Silver, r, radius, Theme.DpiF(1)) : fore = If(onInk, Theme.Silver, Theme.Slate)
            End Select
            Dim x = CInt(r.X) + Theme.Dpi(10)
            Dim box = Rectangle.Round(r)
            If Not String.IsNullOrEmpty(glyph) Then
                Gfx.Glyph(g, glyph, 7.5F, fore, New Rectangle(x, box.Y, Theme.Dpi(14), box.Height))
                x += Theme.Dpi(18)
            End If
            If style = LsPillStyle.Struck Then
                Using f As New Font(Theme.Caption, FontStyle.Strikeout)
                    Gfx.Text(g, text, f, fore, New Rectangle(x, box.Y, box.Right - x, box.Height))
                End Using
            Else
                Gfx.Text(g, text, Theme.Caption, fore, New Rectangle(x, box.Y, box.Right - x, box.Height))
            End If
        End Sub

        Protected Overrides Sub OnTextChanged(e As EventArgs)
            MyBase.OnTextChanged(e)
            FitWidth()
        End Sub

        Private Sub FitWidth()
            Dim w = Gfx.MeasureLine(Text, Font).Width + Theme.Dpi(20)
            If _glyph.Length > 0 Then w += Theme.Dpi(18)
            Width = w
            Invalidate()
        End Sub

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            g.Clear(If(Parent IsNot Nothing, Parent.BackColor, Theme.White))
            Draw(g, New RectangleF(0, 0, Width, Height), _style, _glyph, Text)
        End Sub

    End Class

End Namespace
