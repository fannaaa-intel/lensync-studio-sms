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

        ''' <summary>Sets text, glyph and style for an appointment status (used from Sprint 3 on).</summary>
        Public Sub ShowStatus(status As AppointmentStatus)
            Text = StatusCodes.Display(status)
            Select Case status
                Case AppointmentStatus.Pending : _style = LsPillStyle.Outline : _glyph = Glyphs.Clock
                Case AppointmentStatus.Confirmed : _style = LsPillStyle.Filled : _glyph = Glyphs.Check
                Case AppointmentStatus.CheckedIn : _style = LsPillStyle.Filled : _glyph = Glyphs.Contact
                Case AppointmentStatus.Completed : _style = LsPillStyle.Muted : _glyph = Glyphs.Completed
                Case AppointmentStatus.Cancelled : _style = LsPillStyle.Struck : _glyph = Glyphs.Cancel
                Case Else : _style = LsPillStyle.Dashed : _glyph = Glyphs.Refresh
            End Select
            FitWidth()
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
            Dim r As New RectangleF(0, 0, Width, Height)
            Dim radius = Height / 2.0F
            Dim fore As Color
            Select Case _style
                Case LsPillStyle.Filled
                    Gfx.FillRounded(g, Theme.Ink, r, radius) : fore = Color.White
                Case LsPillStyle.Outline
                    Gfx.FillRounded(g, Theme.White, r, radius)
                    Gfx.DrawRounded(g, Theme.Ink, r, radius, Theme.DpiF(1.25F)) : fore = Theme.Ink
                Case LsPillStyle.Muted
                    Gfx.FillRounded(g, Theme.Mist, r, radius) : fore = Theme.Charcoal
                Case LsPillStyle.Dashed
                    Gfx.DrawRounded(g, Theme.Slate, r, radius, Theme.DpiF(1.25F), dashed:=True) : fore = Theme.Slate
                Case Else
                    Gfx.DrawRounded(g, Theme.Silver, r, radius, Theme.DpiF(1)) : fore = Theme.Slate
            End Select
            Dim x = Theme.Dpi(10)
            If _glyph.Length > 0 Then
                Gfx.Glyph(g, _glyph, 7.5F, fore, New Rectangle(x, 0, Theme.Dpi(14), Height))
                x += Theme.Dpi(18)
            End If
            Dim font = If(_style = LsPillStyle.Struck, New Font(Theme.Caption, FontStyle.Strikeout), Theme.Caption)
            Gfx.Text(g, Text, font, fore, New Rectangle(x, 0, Width - x, Height))
            If _style = LsPillStyle.Struck Then font.Dispose()
        End Sub

    End Class

End Namespace
