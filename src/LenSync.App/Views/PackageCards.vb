Option Strict On
Option Explicit On
Option Infer On

Imports System.Drawing.Drawing2D
Imports LenSync.App.Kit
Imports LenSync.Core.Common
Imports LenSync.Core.Models

Namespace Views

    ''' <summary>Studio details every saved poster shows at the bottom. The logo is owned by whoever set it.</summary>
    Public NotInheritable Class PosterStudio
        Public Property Name As String = String.Empty
        Public Property Line As String = String.Empty
        Public Property Logo As Image
    End Class

    ''' <summary>
    ''' Services → Packages as plain white cards (v1.8, was the poster itself in v1.7): a grid of
    ''' <see cref="PackageCard"/>s that wraps with the window, fills its width and scrolls with the kit's thin
    ''' scrollbar and the mouse wheel. All cards share one height, so names, prices and buttons line up.
    ''' </summary>
    Public NotInheritable Class PackageCardBoard
        Inherits Panel

        Private Const MinCard96 As Integer = 500
        Private Const MaxCard96 As Integer = 640
        Private ReadOnly pnlContent As New Panel With {.BackColor = Theme.Snow}
        Private ReadOnly sbCards As New LsScrollBar()
        Private ReadOnly _cards As New List(Of PackageCard)
        Private _emptyText As String = "No packages yet."
        Private _lines As Integer
        Private Const MinLines As Integer = 5   ' keeps the photo large even when every list is short

        ''' <summary>A card was clicked (Owner: edit; Staff: details).</summary>
        Public Event CardClicked(p As Package)
        ''' <summary>"Save image" on a card.</summary>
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
        Public Sub SetCards(packages As IEnumerable(Of Package), numbers As IDictionary(Of Integer, Integer), photos As IDictionary(Of Integer, Image), canEdit As Boolean)
            Dim list = packages.ToList()
            Dim keepScroll = sbCards.Value
            _lines = If(list.Count = 0, 0, Math.Max(MinLines, list.Max(Function(p) PackageInclusions.Lines(p).Count)))
            pnlContent.SuspendLayout()
            For Each c In _cards
                pnlContent.Controls.Remove(c)
                c.Dispose()
            Next
            _cards.Clear()
            For Each p In list
                Dim photo As Image = Nothing
                If photos IsNot Nothing Then photos.TryGetValue(p.PackageId, photo)
                Dim n = 0
                If numbers IsNot Nothing Then numbers.TryGetValue(p.PackageId, n)
                Dim card As New PackageCard(p, n, photo, canEdit)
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
            Dim gap = Theme.Dpi(12)   ' plus the room each card keeps for its shadow
            ' First assume no scrollbar; if the cards overflow, give it a lane and lay out again.
            For pass = 0 To 1
                Dim w = viewW - If(pass = 1, sbCards.Width + Theme.Dpi(8), 0)
                Dim cols = Math.Max(1, (w + gap) \ (Theme.Dpi(MinCard96) + gap))
                Dim cardW = Math.Min(Theme.Dpi(MaxCard96), (w - gap * (cols - 1)) \ cols)
                Dim cardH = PackageCard.HeightFor(_lines)
                Dim rows = CInt(Math.Ceiling(_cards.Count / CDbl(cols)))
                Dim contentH = If(rows = 0, 0, rows * cardH + (rows - 1) * gap) + Theme.Dpi(4)
                If pass = 0 AndAlso contentH > viewH Then Continue For
                For i = 0 To _cards.Count - 1
                    _cards(i).Bounds = New Rectangle((i Mod cols) * (cardW + gap), (i \ cols) * (cardH + gap), cardW, cardH)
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
    ''' One package on a white card: the photo large on the left (upright, the same crop as the photo picker and about
    ''' that of the poster), and on the right the category, name, price, what's included as a short check list, then
    ''' Edit (Owner) or Details (Staff) and "Save image".
    ''' Deactivated packages are greyed with a "Deactivated" tag, so the state never depends on color alone.
    ''' </summary>
    Public NotInheritable Class PackageCard
        Inherits Control

        Private Const Inset96 As Integer = 4      ' room for the shadow
        Private Const Pad96 As Integer = 22
        Private Const PhotoPad96 As Integer = 14
        Private Const PhotoRatio As Double = 0.76   ' width to height, like PackageDrawer's photo picker
        Private Const LineHeight96 As Integer = 26
        Private Const HeadHeight96 As Integer = 124   ' category, name, price
        Private Const FootHeight96 As Integer = 80    ' the buttons and the space around them

        Private ReadOnly _package As Package
        Private ReadOnly _number As Integer
        Private ReadOnly _photo As Image
        Private ReadOnly _canEdit As Boolean
        Private ReadOnly _lines As List(Of InclusionLine)
        Private ReadOnly btnOpen As New LsButton With {.Kind = LsButtonKind.Secondary}
        Private ReadOnly btnSave As New LsButton With {.Text = "Save image", .Kind = LsButtonKind.Ghost}
        Private _scaled As Bitmap
        Private _hover As Boolean

        Public Event Clicked As EventHandler
        Public Event SaveRequested As EventHandler

        ''' <summary>The shared card height for the longest check list.</summary>
        Public Shared Function HeightFor(lines As Integer) As Integer
            Return Theme.Dpi(Inset96) * 2 + Theme.Dpi(HeadHeight96) + Theme.Dpi(LineHeight96) * lines + Theme.Dpi(FootHeight96)
        End Function

        Private ReadOnly Property PhotoRect As Rectangle
            Get
                Dim m = Theme.Dpi(Inset96 + PhotoPad96)
                Dim h = Math.Max(0, Height - m * 2)
                Return New Rectangle(m, m, CInt(h * PhotoRatio), h)
            End Get
        End Property

        ''' <summary>Left edge and width of the text and buttons beside the photo.</summary>
        Private ReadOnly Property TextLeft As Integer
            Get
                Return PhotoRect.Right + Theme.Dpi(Pad96)
            End Get
        End Property

        Private ReadOnly Property TextWidth As Integer
            Get
                Return Math.Max(0, Width - Theme.Dpi(Inset96 + Pad96) - TextLeft)
            End Get
        End Property
        Public Sub New(p As Package, number As Integer, photo As Image, canEdit As Boolean)
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or ControlStyles.UserPaint, True)
            SetStyle(ControlStyles.Selectable, False)   ' the Edit / Details button is the keyboard's way in
            _package = p
            _number = number
            _photo = photo
            _canEdit = canEdit
            _lines = PackageInclusions.Lines(p)
            BackColor = Theme.White
            Cursor = Cursors.Hand
            TabStop = False
            btnOpen.Text = If(canEdit, "Edit", "Details")
            btnSave.Visible = p.IsActive   ' a deactivated package is not advertised
            Controls.Add(btnOpen)
            Controls.Add(btnSave)
            AddHandler btnOpen.Click, Sub(s, e) RaiseEvent Clicked(Me, EventArgs.Empty)
            AddHandler btnSave.Click, Sub(s, e) RaiseEvent SaveRequested(Me, EventArgs.Empty)
            For Each b In {btnOpen, btnSave}
                AddHandler b.MouseLeave, Sub(s, e) UpdateHover()
            Next
            AccessibleName = $"{p.Name}, {PackageInclusions.PriceText(p.BasePrice)}" & If(p.IsActive, "", ", deactivated")
            btnOpen.AccessibleName = $"{btnOpen.Text} {p.Name}"
            btnSave.AccessibleName = $"Save {p.Name} as image"
        End Sub

        Public ReadOnly Property Package As Package
            Get
                Return _package
            End Get
        End Property

        ''' <summary>"PACKAGE #n" on the saved poster; 0 when deactivated.</summary>
        Public ReadOnly Property Number As Integer
            Get
                Return _number
            End Get
        End Property

        Protected Overrides Sub OnLayout(e As LayoutEventArgs)
            MyBase.OnLayout(e)
            Dim x = TextLeft, inner = TextWidth, h = Theme.Dpi(Theme.ButtonHeight)
            Dim y = Height - Theme.Dpi(Inset96 + PhotoPad96) - h   ' level with the photo's bottom edge
            Dim saveW = If(_package.IsActive, btnSave.PreferredWidth(), 0)
            btnSave.Bounds = New Rectangle(x + inner - saveW, y, saveW, h)
            btnOpen.Bounds = New Rectangle(x, y, Math.Max(0, inner - If(saveW > 0, saveW + Theme.Dpi(8), 0)), h)
        End Sub

        Private Sub UpdateHover()
            ' Moving onto a button still counts as being over the card.
            Dim over = ClientRectangle.Contains(PointToClient(MousePosition))
            If over = _hover Then Return
            _hover = over
            Invalidate()
        End Sub

        Protected Overrides Sub OnMouseEnter(e As EventArgs)
            MyBase.OnMouseEnter(e)
            UpdateHover()
        End Sub

        Protected Overrides Sub OnMouseLeave(e As EventArgs)
            MyBase.OnMouseLeave(e)
            UpdateHover()
        End Sub

        Protected Overrides Sub OnMouseClick(e As MouseEventArgs)
            MyBase.OnMouseClick(e)
            If e.Button = MouseButtons.Left Then RaiseEvent Clicked(Me, EventArgs.Empty)
        End Sub

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            g.Clear(Theme.Snow)
            Dim ins = Theme.Dpi(Inset96)
            Dim radius = Theme.DpiF(Theme.Radius)
            Dim card As New RectangleF(ins, ins, Width - ins * 2, Height - ins * 2)
            Gfx.Shadow(g, card, radius, If(_hover, 5, 2))
            Gfx.FillRounded(g, Theme.White, card, radius)

            Dim y = ins
            PaintPhoto(g, PhotoRect)
            Gfx.DrawRounded(g, If(_hover, Theme.Silver, Theme.Mist), card, radius, Theme.DpiF(1))

            Dim active = _package.IsActive
            Dim x = TextLeft, w = TextWidth
            Dim strong = If(active, Theme.Ink, Theme.Slate)
            Dim tagW = If(active, 0, PaintTag(g, x + w, y + Theme.Dpi(16)))
            Gfx.Text(g, _package.Category, Theme.Small, Theme.Slate, New Rectangle(x, y + Theme.Dpi(18), w - tagW, Theme.Dpi(20)))
            Gfx.Text(g, _package.Name, Theme.TitleSmall, strong, New Rectangle(x, y + Theme.Dpi(38), w, Theme.Dpi(28)))
            Gfx.Text(g, Validators.FormatMoney(_package.BasePrice), Theme.Title, strong, New Rectangle(x, y + Theme.Dpi(68), w, Theme.Dpi(36)))

            y += Theme.Dpi(HeadHeight96)
            Using p As New Pen(Theme.Mist, 1)
                g.DrawLine(p, x, y - Theme.Dpi(10), x + w, y - Theme.Dpi(10))
            End Using
            Dim lineH = Theme.Dpi(LineHeight96)
            For Each line In _lines
                Gfx.Glyph(g, Glyphs.Check, 8.5F, strong, New Rectangle(x, y, Theme.Dpi(14), lineH))
                Gfx.Text(g, line.Text, Theme.Small, If(active, Theme.Charcoal, Theme.Slate), New Rectangle(x + Theme.Dpi(24), y, w - Theme.Dpi(24), lineH))
                y += lineH
            Next
        End Sub

        ''' <summary>The photo (cropped to fill), or a frame that says there is none yet.</summary>
        Private Sub PaintPhoto(g As Graphics, r As Rectangle)
            If r.Width <= 0 OrElse r.Height <= 0 Then Return
            Using clip = Gfx.RoundedRect(r, Theme.DpiF(Theme.RadiusSmall))
                If _photo Is Nothing Then
                    Using b As New SolidBrush(Theme.SnowHover)
                        g.FillPath(b, clip)
                    End Using
                    Dim cy = r.Y + r.Height \ 2
                    Dim middle = TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter
                    Gfx.Glyph(g, Glyphs.Picture, 28.0F, Theme.Silver, New Rectangle(r.X, cy - Theme.Dpi(52), r.Width, Theme.Dpi(48)))
                    Gfx.Text(g, "No photo yet", Theme.BodyBold, Theme.Slate, New Rectangle(r.X, cy + Theme.Dpi(4), r.Width, Theme.Dpi(24)), middle)
                    If _canEdit Then Gfx.Text(g, "Click to add one", Theme.Small, Theme.Slate, New Rectangle(r.X, cy + Theme.Dpi(28), r.Width, Theme.Dpi(20)), middle)
                    Return
                End If
                If _scaled Is Nothing OrElse _scaled.Size <> r.Size Then
                    _scaled?.Dispose()
                    _scaled = Cropped(_photo, r.Size)
                End If
                Using b As New TextureBrush(_scaled)
                    b.TranslateTransform(r.X, r.Y)
                    g.FillPath(b, clip)
                End Using
                If Not _package.IsActive Then
                    Using b As New SolidBrush(Color.FromArgb(150, Theme.White))
                        g.FillPath(b, clip)
                    End Using
                End If
            End Using
        End Sub

        ''' <summary>Scaled once per size, so scrolling never resamples the full photo.</summary>
        Private Shared Function Cropped(img As Image, size As Size) As Bitmap
            Dim bmp As New Bitmap(size.Width, size.Height)
            Dim scale = Math.Max(size.Width / CDbl(img.Width), size.Height / CDbl(img.Height))
            Dim sw = CSng(size.Width / scale), sh = CSng(size.Height / scale)
            Using g = Graphics.FromImage(bmp)
                g.InterpolationMode = InterpolationMode.HighQualityBicubic
                g.PixelOffsetMode = PixelOffsetMode.HighQuality
                g.DrawImage(img, New RectangleF(0, 0, size.Width, size.Height), New RectangleF((img.Width - sw) / 2, (img.Height - sh) / 2, sw, sh), GraphicsUnit.Pixel)
            End Using
            Return bmp
        End Function

        ''' <summary>"Deactivated" in words on an outlined pill ending at <paramref name="right"/>; returns the width it takes.</summary>
        Private Shared Function PaintTag(g As Graphics, right As Integer, top As Integer) As Integer
            Const Text As String = "Deactivated"
            Dim w = Gfx.MeasureLine(Text, Theme.Caption).Width + Theme.Dpi(20)
            Dim r As New Rectangle(right - w, top, w, Theme.Dpi(24))
            Gfx.FillRounded(g, Theme.White, r, r.Height / 2.0F)
            Gfx.DrawRounded(g, Theme.Slate, r, r.Height / 2.0F, Theme.DpiF(1))
            Gfx.Text(g, Text, Theme.Caption, Theme.Slate, r, TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter)
            Return w + Theme.Dpi(8)
        End Function

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then _scaled?.Dispose()
            MyBase.Dispose(disposing)
        End Sub

    End Class

End Namespace
