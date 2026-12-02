Option Strict On
Option Explicit On
Option Infer On

Imports System.Globalization
Imports LenSync.App.Kit
Imports LenSync.Core.Common
Imports LenSync.Core.Models

Namespace Views

    ''' <summary>
    ''' Client profile in the shell's inspector (PLAN.md §6.2): contact details, counts, last visit, notes,
    ''' Edit and (Owner only) Archive/Restore, then appointment history. Everything is drawn except the buttons.
    ''' </summary>
    Public NotInheritable Class ClientInspector
        Inherits Panel

        Private ReadOnly _en As CultureInfo = CultureInfo.GetCultureInfo("en-US")
        Private _profile As ClientProfile
        Private ReadOnly btnEdit As New LsButton With {.Text = "Edit", .Kind = LsButtonKind.Primary, .Glyph = ChrW(&HE70F)}
        Private ReadOnly btnArchive As New LsButton With {.Text = "Archive", .Kind = LsButtonKind.Secondary}
        Private _buttonsTop As Integer

        Public Event EditRequested As EventHandler
        Public Event ArchiveRequested As EventHandler

        Public Sub New(canArchive As Boolean)
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or ControlStyles.UserPaint, True)
            BackColor = Theme.White
            Dock = DockStyle.Fill
            _canArchive = canArchive
            Controls.Add(btnEdit)
            Controls.Add(btnArchive)
            AddHandler btnEdit.Click, Sub(s, e) RaiseEvent EditRequested(Me, EventArgs.Empty)
            AddHandler btnArchive.Click, Sub(s, e) RaiseEvent ArchiveRequested(Me, EventArgs.Empty)
            ShowProfile(Nothing)
        End Sub

        Private ReadOnly _canArchive As Boolean

        Public ReadOnly Property Profile As ClientProfile
            Get
                Return _profile
            End Get
        End Property

        Public Sub ShowProfile(p As ClientProfile)
            _profile = p
            Dim archived = p IsNot Nothing AndAlso p.Client.IsArchived
            btnArchive.Text = If(archived, "Restore", "Archive…")
            btnArchive.Glyph = If(archived, Glyphs.Refresh, ChrW(&HE7B8))
            ' With no client selected, both buttons hide (the hint text replaces the whole profile).
            btnEdit.Visible = p IsNot Nothing
            btnArchive.Visible = _canArchive AndAlso p IsNot Nothing
            PerformLayout()
            Invalidate()
        End Sub

        Private ReadOnly Property Pad As Integer
            Get
                Return Theme.Dpi(24)
            End Get
        End Property

        Private ReadOnly Property InnerWidth As Integer
            Get
                Return Width - Pad * 2
            End Get
        End Property

        ''' <summary>Y where the buttons sit; depends on whether the notes box shows.</summary>
        Private Function ComputeButtonsTop() As Integer
            Dim y = Theme.Dpi(24) + Theme.Dpi(56) + Theme.Dpi(16)     ' header
            y += Theme.Dpi(24) * 3 + Theme.Dpi(12)                     ' contact rows
            y += Theme.Dpi(68) + Theme.Dpi(10)                         ' stat tiles
            y += Theme.Dpi(22) + Theme.Dpi(12)                         ' last visit
            If _profile IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(_profile.Client.Notes) Then
                y += NotesHeight() + Theme.Dpi(16)
            End If
            Return y
        End Function

        Private Function NotesHeight() As Integer
            Dim text = _profile.Client.Notes.Trim()
            Dim h = Gfx.MeasureParagraph(text, Theme.Small, InnerWidth - Theme.Dpi(48)).Height
            Return Math.Min(Theme.Dpi(110), h) + Theme.Dpi(24)
        End Function

        Protected Overrides Sub OnLayout(e As LayoutEventArgs)
            MyBase.OnLayout(e)
            _buttonsTop = ComputeButtonsTop()
            Dim gap = Theme.Dpi(8)
            Dim h = Theme.Dpi(Theme.ButtonHeight)
            If btnArchive.Visible Then
                Dim w = (InnerWidth - gap) \ 2
                btnEdit.Bounds = New Rectangle(Pad, _buttonsTop, w, h)
                btnArchive.Bounds = New Rectangle(Pad + w + gap, _buttonsTop, InnerWidth - w - gap, h)
            Else
                btnEdit.Bounds = New Rectangle(Pad, _buttonsTop, InnerWidth, h)
            End If
        End Sub

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            g.Clear(Theme.White)
            Using p As New Pen(Theme.Mist, 1)
                g.DrawLine(p, 0, 0, 0, Height)
            End Using
            If _profile Is Nothing Then
                Gfx.Text(g, "Client details", Theme.TitleSmall, Theme.Ink, New Rectangle(Pad, Theme.Dpi(28), InnerWidth, Theme.Dpi(26)))
                Dim hint = "Select a client in the list to see their contact details, visits and notes."
                Gfx.Paragraph(g, hint, Theme.Small, Theme.Slate, New Rectangle(Pad, Theme.Dpi(66), InnerWidth, Theme.Dpi(60)))
                Return
            End If
            Dim c = _profile.Client
            Dim y = Theme.Dpi(24)

            ' Header: initials disc, name, since.
            Dim d = Theme.Dpi(52)
            Dim disc As New Rectangle(Pad, y + Theme.Dpi(2), d, d)
            Using b As New SolidBrush(If(c.IsArchived, Theme.Silver, Theme.Ink))
                g.FillEllipse(b, disc)
            End Using
            Dim initials = New SessionUser(0, c.FullName, "", UserRole.Staff, False).Initials
            Gfx.Text(g, initials, Theme.BodyBold, Color.White, disc, TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter)
            Dim tx = disc.Right + Theme.Dpi(14)
            Gfx.Text(g, c.FullName, Theme.TitleSmall, Theme.Ink, New Rectangle(tx, y + Theme.Dpi(4), Width - tx - Pad, Theme.Dpi(26)))
            Dim since = "Client since " & c.CreatedAt.ToString(Theme.DateFormat, _en) & If(c.IsArchived, " · Archived", "")
            Gfx.Text(g, since, Theme.Small, Theme.Slate, New Rectangle(tx, y + Theme.Dpi(32), Width - tx - Pad, Theme.Dpi(20)))
            y += Theme.Dpi(56) + Theme.Dpi(16)

            ' Contact rows.
            KeyValue(g, Glyphs.Contact, "Mobile", Validators.FormatMobile(c.MobileNo), y) : y += Theme.Dpi(24)
            KeyValue(g, ChrW(&HE715), "Email", If(c.Email, "—"), y) : y += Theme.Dpi(24)
            KeyValue(g, ChrW(&HE8BD), "Messenger", If(c.SocialHandle, "—"), y) : y += Theme.Dpi(24) + Theme.Dpi(12)

            ' Stat tiles.
            Dim gap = Theme.Dpi(8)
            Dim tw = (InnerWidth - gap * 2) \ 3
            Tile(g, New Rectangle(Pad, y, tw, Theme.Dpi(68)), _profile.Sessions, "Sessions")
            Tile(g, New Rectangle(Pad + tw + gap, y, tw, Theme.Dpi(68)), _profile.Upcoming, "Upcoming")
            Tile(g, New Rectangle(Pad + (tw + gap) * 2, y, InnerWidth - (tw + gap) * 2, Theme.Dpi(68)), _profile.Cancelled, "Cancelled")
            y += Theme.Dpi(68) + Theme.Dpi(10)
            Dim last = If(_profile.LastVisit.HasValue, _profile.LastVisit.Value.ToString(Theme.DateFormat, _en), "No visits yet")
            Gfx.Text(g, "Last visit:  " & last, Theme.Small, Theme.Charcoal, New Rectangle(Pad, y, InnerWidth, Theme.Dpi(22)))
            y += Theme.Dpi(22) + Theme.Dpi(12)

            ' Notes.
            If Not String.IsNullOrWhiteSpace(c.Notes) Then
                Dim nh = NotesHeight()
                Dim box As New RectangleF(Pad, y, InnerWidth, nh)
                Gfx.FillRounded(g, Theme.Snow, box, Theme.DpiF(Theme.RadiusSmall))
                Gfx.DrawRounded(g, Theme.Mist, box, Theme.DpiF(Theme.RadiusSmall))
                Gfx.Glyph(g, ChrW(&HE70F), 9.0F, Theme.Slate, New Rectangle(Pad + Theme.Dpi(12), y + Theme.Dpi(12), Theme.Dpi(16), Theme.Dpi(18)))
                Using clip As New Region(Rectangle.Round(box))
                    g.Clip = clip
                    Gfx.Paragraph(g, c.Notes.Trim(), Theme.Small, Theme.Charcoal, New Rectangle(Pad + Theme.Dpi(36), y + Theme.Dpi(12), InnerWidth - Theme.Dpi(48), nh - Theme.Dpi(20)))
                    g.ResetClip()
                End Using
            End If

            ' History under the buttons.
            y = _buttonsTop + Theme.Dpi(Theme.ButtonHeight) + Theme.Dpi(24)
            Gfx.Text(g, "HISTORY", Theme.Caption, Theme.Slate, New Rectangle(Pad, y, InnerWidth, Theme.Dpi(18)))
            y += Theme.Dpi(24)
            If _profile.History.Count = 0 Then
                Gfx.Paragraph(g, "No appointments yet. Book one from Appointments (Ctrl+N).", Theme.Small, Theme.Slate, New Rectangle(Pad, y, InnerWidth, Theme.Dpi(40)))
                Return
            End If
            Dim rowH = Theme.Dpi(48)
            Dim shown = 0
            For Each hItem In _profile.History
                If y + rowH > Height - Theme.Dpi(28) Then Exit For
                Gfx.Text(g, hItem.StartAt.ToString("MMM d", _en), Theme.Label, Theme.Ink, New Rectangle(Pad, y + Theme.Dpi(4), Theme.Dpi(80), Theme.Dpi(20)))
                Gfx.Text(g, hItem.StartAt.ToString(Theme.TimeFormat, _en), Theme.Hint, Theme.Slate, New Rectangle(Pad, y + Theme.Dpi(24), Theme.Dpi(80), Theme.Dpi(18)))
                Dim mx = Pad + Theme.Dpi(88)
                Dim mw = InnerWidth - Theme.Dpi(88) - Theme.Dpi(96)
                Gfx.Text(g, hItem.PackageName, Theme.Small, Theme.Ink, New Rectangle(mx, y + Theme.Dpi(4), mw, Theme.Dpi(20)))
                Gfx.Text(g, hItem.RefCode, Theme.Hint, Theme.Slate, New Rectangle(mx, y + Theme.Dpi(24), mw, Theme.Dpi(18)))
                Gfx.Text(g, StatusCodes.Display(hItem.Status), Theme.Caption, Theme.Charcoal, New Rectangle(Width - Pad - Theme.Dpi(96), y, Theme.Dpi(96), Theme.Dpi(44)), TextFormatFlags.Right Or TextFormatFlags.VerticalCenter)
                Using p As New Pen(Theme.Mist, 1)
                    g.DrawLine(p, Pad, y + rowH - 2, Width - Pad, y + rowH - 2)
                End Using
                y += rowH
                shown += 1
            Next
            If shown < _profile.History.Count Then
                Gfx.Text(g, $"+{_profile.History.Count - shown} more", Theme.Hint, Theme.Slate, New Rectangle(Pad, y + Theme.Dpi(4), InnerWidth, Theme.Dpi(18)))
            End If
        End Sub

        Private Sub KeyValue(g As Graphics, glyph As String, key As String, value As String, y As Integer)
            Gfx.Glyph(g, glyph, 9.0F, Theme.Slate, New Rectangle(Pad, y, Theme.Dpi(16), Theme.Dpi(22)))
            Gfx.Text(g, key, Theme.Small, Theme.Slate, New Rectangle(Pad + Theme.Dpi(24), y, Theme.Dpi(92), Theme.Dpi(22)))
            Gfx.Text(g, value, Theme.Label, Theme.Ink, New Rectangle(Pad + Theme.Dpi(120), y, InnerWidth - Theme.Dpi(120), Theme.Dpi(22)))
        End Sub

        Private Shared Sub Tile(g As Graphics, r As Rectangle, value As Integer, caption As String)
            Gfx.DrawRounded(g, Theme.Mist, r, Theme.DpiF(Theme.RadiusSmall))
            Gfx.Text(g, value.ToString(), Theme.TitleSmall, Theme.Ink, New Rectangle(r.X, r.Y + Theme.Dpi(10), r.Width, Theme.Dpi(28)), TextFormatFlags.HorizontalCenter)
            Gfx.Text(g, caption, Theme.Hint, Theme.Slate, New Rectangle(r.X, r.Y + Theme.Dpi(42), r.Width, Theme.Dpi(18)), TextFormatFlags.HorizontalCenter)
        End Sub

    End Class

End Namespace
