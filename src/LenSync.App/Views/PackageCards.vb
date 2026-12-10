Option Strict On
Option Explicit On
Option Infer On

Imports System.Drawing.Drawing2D
Imports System.Drawing.Imaging
Imports LenSync.App.Kit
Imports LenSync.Core.Models

Namespace Views

    ''' <summary>Studio details every poster shows at the bottom. The logo is owned by whoever set it.</summary>
    Public NotInheritable Class PosterStudio
        Public Property Name As String = String.Empty
        Public Property Line As String = String.Empty
        Public Property Logo As Image
    End Class

    ''' <summary>
    ''' Services → Packages as marketing cards (v1.7): a grid of <see cref="PackageCard"/>s that wraps with the window
    ''' (330–520 px a card: a whole card fits the height, and the poster text stays readable) and scrolls with the kit's thin scrollbar and the
    ''' mouse wheel. Each card is the package poster itself (<see cref="PackagePoster"/>), with "Save as image" below.
    ''' </summary>
    Public NotInheritable Class PackageCardBoard
        Inherits Panel

        Private Const MinCard96 As Integer = 330
        Private Const MaxCard96 As Integer = 520
        Private ReadOnly pnlContent As New Panel With {.BackColor = Theme.Snow}
        Private ReadOnly sbCards As New LsScrollBar()
        Private ReadOnly _cards As New List(Of PackageCard)
        Private _emptyText As String = "No packages yet."

        ''' <summary>A card was clicked (Owner: edit; Staff: details).</summary>
        Public Event CardClicked(p As Package)
        ''' <summary>"Save as image" on a card.</summary>
        Public Event SaveRequested(card As PackageCard)

        Public Sub New()
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or ControlStyles.UserPaint, True)
            BackColor = Theme.Snow
            Controls.Add(pnlContent)
            Controls.Add(sbCards)
            AddHandler sbCards.ValueChanged, Sub(s, e) pnlContent.Top = -sbCards.Value
            AddHandler pnlContent.MouseWheel, AddressOf Wheel
        End Sub

        Public ReadOnly Property Cards As IReadOnlyList(Of PackageCard)
            Get
                Return _cards
            End Get
        End Property

        Public Property EmptyText As String
            Get
                Return _emptyText
            End Get
            Set(value As String)
                _emptyText = If(value, String.Empty)
                Invalidate()
            End Set
        End Property

        ''' <summary>Replaces the cards. <paramref name="photos"/> are borrowed (the caller disposes them).</summary>
        Public Sub SetCards(packages As IEnumerable(Of Package), numbers As IDictionary(Of Integer, Integer), photos As IDictionary(Of Integer, Image),
                            studio As PosterStudio, canEdit As Boolean)
            Dim keepScroll = sbCards.Value
            pnlContent.SuspendLayout()
            For Each c In _cards
                pnlContent.Controls.Remove(c)
                c.Dispose()
            Next
            _cards.Clear()
            For Each p In packages
                Dim photo As Image = Nothing
                If photos IsNot Nothing Then photos.TryGetValue(p.PackageId, photo)
                Dim n = 0
                If numbers IsNot Nothing Then numbers.TryGetValue(p.PackageId, n)
                Dim card As New PackageCard(p, n, photo, studio, canEdit)
                AddHandler card.Clicked, Sub(s, e) RaiseEvent CardClicked(DirectCast(s, PackageCard).Package)
                AddHandler card.SaveRequested, Sub(s, e) RaiseEvent SaveRequested(DirectCast(s, PackageCard))
                AddHandler card.MouseWheel, AddressOf Wheel
                _cards.Add(card)
                pnlContent.Controls.Add(card)
            Next
            pnlContent.ResumeLayout(False)
            LayoutCards()
            sbCards.Value = keepScroll
            Invalidate()
        End Sub

        Protected Overrides Sub OnResize(e As EventArgs)
            MyBase.OnResize(e)
            LayoutCards()
        End Sub

        Private Sub LayoutCards()
            Dim viewW = ClientSize.Width, viewH = ClientSize.Height
            If viewW <= 0 OrElse viewH <= 0 Then Return
            Dim gap = Theme.Dpi(20)
            ' A whole card (poster and its Save as image) should fit the height, so no card is ever cut at 1280 × 720;
            ' within that, the cards are as large as the width allows (more columns on wider windows).
            Dim target = Math.Max(Theme.Dpi(MinCard96), Math.Min(Theme.Dpi(MaxCard96), viewH - PackageCard.FooterHeight - Theme.Dpi(4)))
            ' First assume no scrollbar; if the cards overflow, give it a lane and lay out again.
            For pass = 0 To 1
                Dim w = viewW - If(pass = 1, sbCards.Width + Theme.Dpi(8), 0)
                ' Round the column count up (fewer empty margins), then back off while cards would be too small to read.
                Dim cols = Math.Max(1, CInt(Math.Ceiling((w + gap) / CDbl(target + gap))))
                While cols > 1 AndAlso (w - gap * (cols - 1)) \ cols < Theme.Dpi(MinCard96)
                    cols -= 1
                End While
                Dim cardW = Math.Min(target, (w - gap * (cols - 1)) \ cols)
                Dim used = cardW * cols + gap * (cols - 1)
                Dim x0 = Math.Max(0, (w - used) \ 2)
                Dim cardH = cardW + PackageCard.FooterHeight
                Dim rows = CInt(Math.Ceiling(_cards.Count / CDbl(cols)))
                Dim contentH = If(rows = 0, 0, rows * cardH + (rows - 1) * gap) + Theme.Dpi(4)
                If pass = 0 AndAlso contentH > viewH Then Continue For
                For i = 0 To _cards.Count - 1
                    _cards(i).Bounds = New Rectangle(x0 + (i Mod cols) * (cardW + gap), (i \ cols) * (cardH + gap), cardW, cardH)
                Next
                pnlContent.Bounds = New Rectangle(0, -sbCards.Value, w, Math.Max(viewH, contentH))
                sbCards.Maximum = contentH
                sbCards.LargeChange = viewH
                sbCards.Bounds = New Rectangle(viewW - sbCards.Width, 0, sbCards.Width, viewH)
                sbCards.Visible = sbCards.IsNeeded
                sbCards.BringToFront()
                pnlContent.Top = -sbCards.Value
                Exit For
            Next
        End Sub

        Private Sub Wheel(sender As Object, e As MouseEventArgs)
            If Not sbCards.IsNeeded Then Return
            sbCards.Value -= e.Delta * Theme.Dpi(96) \ 120
            Dim h = TryCast(e, HandledMouseEventArgs)
            If h IsNot Nothing Then h.Handled = True
        End Sub

        Protected Overrides Sub OnMouseWheel(e As MouseEventArgs)
            MyBase.OnMouseWheel(e)
            Wheel(Me, e)
        End Sub

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            MyBase.OnPaint(e)
            If _cards.Count = 0 Then
                Gfx.Paragraph(e.Graphics, _emptyText, Theme.Small, Theme.Slate, New Rectangle(Theme.Dpi(8), Theme.Dpi(12), Width - Theme.Dpi(16), Theme.Dpi(60)))
            End If
        End Sub

    End Class

    ''' <summary>
    ''' One package as its poster, plus a footer with the state and "Save as image". The poster is rendered once per
    ''' size into a bitmap (a resize waits a moment before re-rendering, so dragging the window stays smooth).
    ''' Deactivated packages are shown greyed out with a "Deactivated" tag, so the state never depends on color alone.
    ''' Hover draws gold viewfinder corners; a click edits (Owner) or opens the details (Staff).
    ''' </summary>
    Public NotInheritable Class PackageCard
        Inherits Control

        Private ReadOnly _package As Package
        Private ReadOnly _number As Integer
        Private ReadOnly _photo As Image
        Private ReadOnly _studio As PosterStudio
        Private ReadOnly _canEdit As Boolean
        Private ReadOnly btnSave As New LsButton With {.Text = "Save as image", .Kind = LsButtonKind.Secondary, .Glyph = Glyphs.Save}
        Private ReadOnly tmrRender As New Timer With {.Interval = 140}
        Private _poster As Bitmap
        Private _hover As Boolean

        Public Event Clicked As EventHandler
        Public Event SaveRequested As EventHandler

        Public Shared ReadOnly Property FooterHeight As Integer
            Get
                Return Theme.Dpi(60)
            End Get
        End Property

        Public Sub New(p As Package, number As Integer, photo As Image, studio As PosterStudio, canEdit As Boolean)
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or ControlStyles.UserPaint Or ControlStyles.Selectable, True)
            _package = p
            _number = number
            _photo = photo
            _studio = studio
            _canEdit = canEdit
            BackColor = Theme.Snow
            Cursor = Cursors.Hand
            TabStop = True
            Controls.Add(btnSave)
            AddHandler btnSave.Click, Sub(s, e) RaiseEvent SaveRequested(Me, EventArgs.Empty)
            btnSave.Visible = p.IsActive   ' a deactivated package is not advertised
            AddHandler tmrRender.Tick, Sub(s, e)
                                           tmrRender.Stop()
                                           RenderPoster()
                                           Invalidate()
                                       End Sub
            AccessibleName = $"{p.Name}, {PackageInclusions.PriceText(p.BasePrice)}" & If(p.IsActive, "", ", deactivated")
        End Sub

        Public ReadOnly Property Package As Package
            Get
                Return _package
            End Get
        End Property

        Public ReadOnly Property Number As Integer
            Get
                Return _number
            End Get
        End Property

        ''' <summary>The same poster as the card, for "Save as image" (1080 × 1080 by default).</summary>
        Public Function PosterData(forScreen As Boolean) As PosterData
            Return New PosterData With {
                .Package = _package, .Number = _number, .Photo = _photo, .ForScreen = forScreen,
                .StudioName = If(_studio Is Nothing, "", _studio.Name), .StudioLine = If(_studio Is Nothing, "", _studio.Line),
                .StudioLogo = If(_studio Is Nothing, Nothing, _studio.Logo)}
        End Function

        Private ReadOnly Property PosterRect As Rectangle
            Get
                Return New Rectangle(0, 0, Width, Math.Max(0, Height - FooterHeight))
            End Get
        End Property

        Private Sub RenderPoster()
            Dim side = Math.Min(Width, Height - FooterHeight)
            If side <= 8 Then Return
            If _poster IsNot Nothing AndAlso _poster.Width = side Then Return
            _poster?.Dispose()
            _poster = PackagePoster.RenderBitmap(PosterData(forScreen:=True), side)
        End Sub

        Protected Overrides Sub OnSizeChanged(e As EventArgs)
            MyBase.OnSizeChanged(e)
            If _poster Is Nothing Then
                RenderPoster()
            Else
                tmrRender.Stop()
                tmrRender.Start()
            End If
            Dim h = Theme.Dpi(Theme.ButtonHeight)
            btnSave.Width = btnSave.PreferredWidth()
            btnSave.Location = New Point(Width - btnSave.Width - Theme.Dpi(12), Height - FooterHeight + (FooterHeight - h) \ 2)
            btnSave.Height = h
        End Sub

        Protected Overrides Sub OnMouseEnter(e As EventArgs)
            _hover = True
            Invalidate()
            MyBase.OnMouseEnter(e)
        End Sub

        Protected Overrides Sub OnMouseLeave(e As EventArgs)
            ' Leaving for the Save button still counts as being over the card.
            _hover = ClientRectangle.Contains(PointToClient(MousePosition))
            Invalidate()
            MyBase.OnMouseLeave(e)
        End Sub

        Protected Overrides Sub OnMouseClick(e As MouseEventArgs)
            MyBase.OnMouseClick(e)
            If e.Button = MouseButtons.Left AndAlso e.Y < Height - FooterHeight Then RaiseEvent Clicked(Me, EventArgs.Empty)
        End Sub

        Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
            MyBase.OnKeyDown(e)
            If e.KeyCode = Keys.Enter OrElse e.KeyCode = Keys.Space Then RaiseEvent Clicked(Me, EventArgs.Empty)
        End Sub

        Protected Overrides Sub OnGotFocus(e As EventArgs)
            MyBase.OnGotFocus(e)
            Invalidate()
        End Sub

        Protected Overrides Sub OnLostFocus(e As EventArgs)
            MyBase.OnLostFocus(e)
            Invalidate()
        End Sub

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            g.InterpolationMode = InterpolationMode.HighQualityBicubic
            g.Clear(Theme.Snow)
            Dim radius = Theme.DpiF(Theme.Radius)
            Dim card As New RectangleF(0.5F, 0.5F, Width - 1.0F, Height - 1.0F)
            Gfx.FillRounded(g, Theme.White, card, radius)

            ' The poster, with rounded top corners.
            Dim pr = PosterRect
            If _poster IsNot Nothing Then
                Using clip = TopRounded(pr, radius)
                    Dim st = g.Save()
                    g.SetClip(clip, CombineMode.Intersect)
                    If _package.IsActive Then
                        g.DrawImage(_poster, pr)
                    Else
                        ' Greyed out: grayscale at reduced strength over white.
                        Using ia As New ImageAttributes()
                            ia.SetColorMatrix(Grayscale(0.42F))
                            g.DrawImage(_poster, pr, 0, 0, _poster.Width, _poster.Height, GraphicsUnit.Pixel, ia)
                        End Using
                    End If
                    g.Restore(st)
                End Using
            End If
            If Not _package.IsActive Then PaintTag(g, pr)

            ' Footer: what clicking does (or the state), then Save as image on the right.
            Dim fy = Height - FooterHeight
            Using p As New Pen(Theme.Mist, 1)
                g.DrawLine(p, 0, fy, Width, fy)
            End Using
            Dim note = If(Not _package.IsActive, "Deactivated · not bookable",
                          If(_canEdit, "Click the poster to edit", $"{_package.DurationMin} min · {PackageInclusions.PriceText(_package.BasePrice)}"))
            Gfx.Glyph(g, If(_package.IsActive, If(_canEdit, Glyphs.Edit, Glyphs.Clock), Glyphs.Cancel), 9.0F, Theme.Slate,
                      New Rectangle(Theme.Dpi(14), fy, Theme.Dpi(18), FooterHeight))
            Gfx.Text(g, note, Theme.Small, Theme.Charcoal, New Rectangle(Theme.Dpi(38), fy, Math.Max(0, btnSave.Left - Theme.Dpi(46)), FooterHeight))

            Gfx.DrawRounded(g, If(_hover OrElse Focused, Theme.GoldDeep, Theme.Mist), card, radius, If(_hover OrElse Focused, Theme.DpiF(1.5F), 1.0F))
            If _hover OrElse Focused Then
                Dim m = Theme.DpiF(7)
                Gfx.Viewfinder(g, New RectangleF(m, m, Width - m * 2, pr.Height - m * 2), Theme.Gold, Theme.DpiF(16), Theme.DpiF(3))
            End If
        End Sub

        ''' <summary>"Deactivated" in words on a white pill with a struck glyph, top-right of the poster.</summary>
        Private Shared Sub PaintTag(g As Graphics, pr As Rectangle)
            Dim text = "Deactivated"
            Dim w = Gfx.MeasureLine(text, Theme.Label).Width + Theme.Dpi(40)
            Dim h = Theme.Dpi(28)
            Dim r As New RectangleF(pr.Right - w - Theme.Dpi(16), pr.Y + Theme.Dpi(16), w, h)
            Gfx.FillRounded(g, Theme.White, r, h / 2.0F)
            Gfx.DrawRounded(g, Theme.Ink, r, h / 2.0F, Theme.DpiF(1.5F))
            Gfx.Glyph(g, Glyphs.Cancel, 8.0F, Theme.Ink, New Rectangle(CInt(r.X) + Theme.Dpi(10), CInt(r.Y), Theme.Dpi(14), h))
            Gfx.Text(g, text, Theme.Label, Theme.Ink, New Rectangle(CInt(r.X) + Theme.Dpi(28), CInt(r.Y), CInt(r.Width) - Theme.Dpi(32), h))
        End Sub

        Private Shared Function Grayscale(strength As Single) As ColorMatrix
            ' Luma weights, then blended toward white: deactivated cards read as "faded", not as a different color.
            Dim k = strength
            Dim wR = 0.299F * k, wG = 0.587F * k, wB = 0.114F * k
            Dim lift = 1 - k
            Return New ColorMatrix(New Single()() {
                New Single() {wR, wR, wR, 0, 0},
                New Single() {wG, wG, wG, 0, 0},
                New Single() {wB, wB, wB, 0, 0},
                New Single() {0, 0, 0, 1, 0},
                New Single() {lift, lift, lift, 0, 1}})
        End Function

        Private Shared Function TopRounded(r As Rectangle, radius As Single) As GraphicsPath
            Dim path As New GraphicsPath()
            Dim d = radius * 2
            path.AddArc(r.X, r.Y, d, d, 180, 90)
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90)
            path.AddLine(r.Right, r.Bottom, r.X, r.Bottom)
            path.CloseFigure()
            Return path
        End Function

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then
                tmrRender.Dispose()
                _poster?.Dispose()
            End If
            MyBase.Dispose(disposing)
        End Sub

    End Class

End Namespace
