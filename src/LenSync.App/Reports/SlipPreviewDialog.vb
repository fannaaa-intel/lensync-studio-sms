Option Strict On
Option Explicit On
Option Infer On

Imports System.IO
Imports LenSync.App.Kit
Imports LenSync.Core.Common
Imports LenSync.Core.Models

Namespace Reports

    ''' <summary>
    ''' Small modal preview of the A5 appointment slip (PLAN.md §6.4) over the dimmed window: the rendered page,
    ''' then Close, Save as PDF and Print. Not maximized: it's a dialog (CLAUDE.md window rule).
    ''' </summary>
    Public NotInheritable Class SlipPreviewDialog
        Inherits Form

        Private ReadOnly _slip As AppointmentSlip
        Private ReadOnly _page As Bitmap
        Private ReadOnly btnClose As New LsButton With {.Text = "Close", .Kind = LsButtonKind.Secondary}
        Private ReadOnly btnPdf As New LsButton With {.Text = "Save as PDF", .Kind = LsButtonKind.Secondary, .Glyph = Glyphs.Save}
        Private ReadOnly btnPrint As New LsButton With {.Text = "Print", .Kind = LsButtonKind.Primary, .Glyph = Glyphs.Print}
        Private _doneMessage As String
        Private _savedPath As String

        Private Sub New(slip As AppointmentSlip, page As Bitmap, ownerArea As Rectangle)
            _slip = slip
            _page = page
            FormBorderStyle = FormBorderStyle.None
            StartPosition = FormStartPosition.Manual
            ShowInTaskbar = False
            KeyPreview = True
            BackColor = Theme.White
            Font = Theme.Body
            AutoScaleMode = AutoScaleMode.None
            DoubleBuffered = True
            Dim h = Math.Min(Theme.Dpi(900), ownerArea.Height - Theme.Dpi(48))
            ClientSize = New Size(Theme.Dpi(600), Math.Max(Theme.Dpi(520), h))
            Location = New Point(ownerArea.Left + (ownerArea.Width - Width) \ 2, ownerArea.Top + (ownerArea.Height - Height) \ 2)
            Controls.AddRange(New Control() {btnClose, btnPdf, btnPrint})
            For Each b In {btnClose, btnPdf, btnPrint}
                b.Width = b.PreferredWidth()
            Next
            Dim by = ClientSize.Height - Theme.Dpi(24) - btnPrint.Height
            btnPrint.Location = New Point(ClientSize.Width - Theme.Dpi(28) - btnPrint.Width, by)
            btnPdf.Location = New Point(btnPrint.Left - Theme.Dpi(10) - btnPdf.Width, by)
            btnClose.Location = New Point(Theme.Dpi(28), by)
            AddHandler btnClose.Click, Sub(s, e) Close()
            AddHandler btnPdf.Click, Sub(s, e) SavePdf()
            AddHandler btnPrint.Click, Sub(s, e) PrintSlip()
        End Sub

        ''' <summary>Renders the slip and shows the preview over <paramref name="owner"/>. Rendering errors are reported here.</summary>
        Public Shared Sub ShowSlip(owner As Form, slip As AppointmentSlip)
            Dim page As Bitmap
            Try
                Cursor.Current = Cursors.WaitCursor
                page = SlipReport.RenderPreview(slip, 120)
            Catch ex As Exception
                AppLog.Error("The appointment slip couldn't be drawn.", ex)
                LsDialog.Error(owner, "The slip couldn't be prepared.", "Something in the slip layout failed. The details are in the LenSync log.")
                Return
            Finally
                Cursor.Current = Cursors.Default
            End Try
            Dim area = If(owner IsNot Nothing AndAlso owner.Visible, owner.Bounds, Screen.PrimaryScreen.WorkingArea)
            Using dlg As New SlipPreviewDialog(slip, page, area)
                Dim overlay As DimOverlay = Nothing
                If owner IsNot Nothing AndAlso owner.Visible AndAlso owner.WindowState <> FormWindowState.Minimized Then
                    overlay = New DimOverlay(owner)
                    overlay.Show(owner)
                End If
                Try
                    dlg.ShowDialog(If(overlay IsNot Nothing, CType(overlay, IWin32Window), owner))
                Finally
                    If overlay IsNot Nothing Then
                        overlay.Close()
                        overlay.Dispose()
                    End If
                    If owner IsNot Nothing AndAlso Not owner.IsDisposed Then owner.Activate()
                End Try
                If dlg._savedPath IsNot Nothing Then
                    SaveFeedback.ShowSaved(owner, dlg._savedPath)
                ElseIf dlg._doneMessage IsNot Nothing AndAlso owner IsNot Nothing Then
                    LsToast.Pop(owner, dlg._doneMessage, LsToastKind.Success)
                End If
            End Using
        End Sub

        Private Sub SavePdf()
            Using dlg As New SaveFileDialog With {
                .Title = "Save the slip as PDF", .Filter = "PDF document (*.pdf)|*.pdf", .DefaultExt = "pdf",
                .FileName = _slip.RefCode & ".pdf", .OverwritePrompt = True,
                .InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)}
                If dlg.ShowDialog(Me) <> DialogResult.OK Then Return
                Try
                    Cursor.Current = Cursors.WaitCursor
                    File.WriteAllBytes(dlg.FileName, SlipReport.RenderPdf(_slip))
                    _savedPath = dlg.FileName
                    Close()
                Catch ex As Exception
                    Cursor.Current = Cursors.Default
                    SaveFeedback.ShowFailed(Me, "Saving the slip as PDF failed.", ex)
                Finally
                    Cursor.Current = Cursors.Default
                End Try
            End Using
        End Sub

        Private Sub PrintSlip()
            Try
                If SlipReport.Print(Me, _slip) Then
                    _doneMessage = $"Slip {_slip.RefCode} sent to the printer."
                    Close()
                End If
            Catch ex As Exception
                AppLog.Error("Printing the slip failed.", ex)
                LsDialog.Error(Me, "The slip wasn't printed.", "Check that the printer is on and connected, or save the slip as PDF instead.")
            End Try
        End Sub

        Protected Overrides Sub OnShown(e As EventArgs)
            MyBase.OnShown(e)
            btnPrint.Focus()
        End Sub

        Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
            MyBase.OnKeyDown(e)
            If e.KeyCode = Keys.Escape Then
                Close()
                e.Handled = True
            ElseIf e.KeyData = (Keys.Control Or Keys.P) Then
                PrintSlip()
                e.Handled = True
            End If
        End Sub

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            Dim w = ClientSize.Width, h = ClientSize.Height
            Using p As New Pen(Theme.Silver, 1)
                g.DrawRectangle(p, 0, 0, w - 1, h - 1)
            End Using
            Dim m = Theme.DpiF(10)
            Gfx.Viewfinder(g, New RectangleF(m, m, w - m * 2, h - m * 2), Theme.Ink, Theme.DpiF(18), Theme.DpiF(1.75F))
            Dim x = Theme.Dpi(28)
            Gfx.Text(g, "Appointment slip", Theme.TitleSmall, Theme.Ink, New Rectangle(x, Theme.Dpi(24), w - x * 2, Theme.Dpi(28)))
            Gfx.Text(g, $"A5 · {_slip.RefCode} · {_slip.ClientName}", Theme.Small, Theme.Slate, New Rectangle(x, Theme.Dpi(52), w - x * 2, Theme.Dpi(20)))

            ' The page, scaled to fit, on a Snow well.
            Dim well As New Rectangle(x, Theme.Dpi(84), w - x * 2, btnPrint.Top - Theme.Dpi(16) - Theme.Dpi(84))
            Gfx.FillRounded(g, Theme.Snow, well, Theme.DpiF(Theme.RadiusSmall))
            Dim inner As New Rectangle(well.X + Theme.Dpi(14), well.Y + Theme.Dpi(14), well.Width - Theme.Dpi(28), well.Height - Theme.Dpi(28))
            Dim scale = Math.Min(inner.Width / CDbl(_page.Width), inner.Height / CDbl(_page.Height))
            Dim pw = CInt(_page.Width * scale), ph = CInt(_page.Height * scale)
            Dim pr As New Rectangle(inner.X + (inner.Width - pw) \ 2, inner.Y + (inner.Height - ph) \ 2, pw, ph)
            Gfx.Shadow(g, pr, 0, 4)
            g.InterpolationMode = Drawing2D.InterpolationMode.HighQualityBicubic
            g.DrawImage(_page, pr)
            Using p As New Pen(Theme.Mist, 1)
                g.DrawRectangle(p, pr)
            End Using
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then _page.Dispose()
            MyBase.Dispose(disposing)
        End Sub

    End Class

End Namespace
