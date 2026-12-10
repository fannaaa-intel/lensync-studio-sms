Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.App.Kit

Namespace Shell

    ''' <summary>
    ''' Base for the full-window screens before the shell (Database connection, Setup wizard, Login).
    ''' Opens maximized (PLAN.md §5 window rule): dark <see cref="BrandPanel"/> on the left, white area on the
    ''' right with one centered content column. Subclasses stack controls into <see cref="Column"/> with
    ''' <see cref="Place"/> / <see cref="PlaceRow"/> and call <see cref="FinishColumn"/>.
    ''' v1.6: no Windows frame; the window buttons sit at the white area's top-right corner, and the brand panel
    ''' (or the white area's top strip) moves the window.
    ''' </summary>
    Public Class EntryForm
        Inherits BorderlessWindow

        Protected ReadOnly Brand As New BrandPanel()
        Protected ReadOnly Area As New Panel()
        Protected ReadOnly Column As New Panel()
        Private _y As Integer
        Private _columnWidth As Integer = Theme.Dpi(Theme.FormColumnWidth)

        Public Sub New()
            Text = "LenSync"
            Icon = Gfx.AppIcon()
            AutoScaleMode = AutoScaleMode.None
            Font = Theme.Body
            BackColor = Theme.White
            StartPosition = FormStartPosition.CenterScreen
            MinimumSize = Theme.Dpi(1024, 640)
            Size = Theme.Dpi(1280, 760)
            WindowState = FormWindowState.Maximized
            KeyPreview = True
            DoubleBuffered = True

            Area.Dock = DockStyle.Fill
            Area.BackColor = Theme.White
            Area.AutoScroll = True
            Column.BackColor = Theme.White
            Area.Controls.Add(Column)
            Brand.Dock = DockStyle.Left
            Controls.Add(Area)
            Controls.Add(Brand)
            AddHandler Area.Resize, Sub(s, e) CenterColumn()
            AddCaptionButtons(Me, onDark:=False)
            AddHandler Brand.MouseDown, Sub(s, e) BorderlessWindow.CaptionMouseDown(Brand, e)
            AddHandler Area.MouseDown, Sub(s, e) If e.Y < Theme.Dpi(Theme.CaptionButtonHeight) Then BorderlessWindow.CaptionMouseDown(Area, e)
        End Sub

        ''' <summary>Width of the content column (96-dpi pixels). Set before placing controls.</summary>
        Protected Property ColumnWidth96 As Integer
            Get
                Return CInt(_columnWidth / Theme.DpiScale)
            End Get
            Set(value As Integer)
                _columnWidth = Theme.Dpi(value)
                Column.Width = _columnWidth
            End Set
        End Property

        Protected ReadOnly Property ColumnWidth As Integer
            Get
                Return _columnWidth
            End Get
        End Property

        ''' <summary>
        ''' Starts a fresh stacking pass. Controls are removed, not disposed, so a form can keep its fields and
        ''' re-place them whenever something changes height (a notice appears, a wizard step changes).
        ''' </summary>
        Protected Sub ResetColumn()
            Column.SuspendLayout()
            Column.Controls.Clear()
            _y = 0
        End Sub

        ''' <summary>Adds a control at full column width under the previous one.</summary>
        Protected Function Place(Of T As Control)(c As T, Optional gapAfter As Integer = 12, Optional height As Integer = -1) As T
            c.Location = New Point(0, _y)
            c.Width = _columnWidth
            If height > 0 Then c.Height = Theme.Dpi(height)
            Column.Controls.Add(c)
            _y += c.Height + Theme.Dpi(gapAfter)
            Return c
        End Function

        ''' <summary>Adds two controls side by side, each half the column width.</summary>
        Protected Sub PlaceRow(a As Control, b As Control, Optional gapAfter As Integer = 4)
            Dim gap = Theme.Dpi(16)
            Dim w = (_columnWidth - gap) \ 2
            a.Bounds = New Rectangle(0, _y, w, a.Height)
            b.Bounds = New Rectangle(w + gap, _y, _columnWidth - w - gap, b.Height)
            Column.Controls.Add(a)
            Column.Controls.Add(b)
            _y += Math.Max(a.Height, b.Height) + Theme.Dpi(gapAfter)
        End Sub

        ''' <summary>Adds vertical space.</summary>
        Protected Sub Space(px As Integer)
            _y += Theme.Dpi(px)
        End Sub

        Protected ReadOnly Property CurrentY As Integer
            Get
                Return _y
            End Get
        End Property

        Protected Sub FinishColumn()
            Column.Size = New Size(_columnWidth, _y)
            Column.ResumeLayout()
            CenterColumn()
        End Sub

        Protected Sub CenterColumn()
            Dim brandW = Math.Max(Theme.Dpi(340), Math.Min(Theme.Dpi(600), CInt(ClientSize.Width * 0.38)))
            If Brand.Width <> brandW Then Brand.Width = brandW
            Dim x = Math.Max(Theme.Dpi(32), (Area.ClientSize.Width - Column.Width) \ 2)
            Dim y = Math.Max(Theme.Dpi(32), (Area.ClientSize.Height - Column.Height) \ 2 - Theme.Dpi(20))
            Column.Location = New Point(x - Area.HorizontalScroll.Value, y - Area.VerticalScroll.Value)
        End Sub

        Protected Overrides Sub OnResize(e As EventArgs)
            MyBase.OnResize(e)
            CenterColumn()
        End Sub

    End Class

End Namespace
