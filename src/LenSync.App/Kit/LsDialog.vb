Option Strict On
Option Explicit On
Option Infer On

Namespace Kit

    Public Enum LsDialogKind
        Info
        Success
        Warning
        [Error]
        Confirm
    End Enum

    ''' <summary>
    ''' LenSync's replacement for MessageBox (CLAUDE.md: never MessageBox.Show). A white card with viewfinder
    ''' corners over a dimmed window; fades in, shakes on errors, auto-closes on success. Esc cancels; Enter
    ''' presses the focused button. Confirm focuses the safe choice by default.
    ''' </summary>
    Public NotInheritable Class LsDialog
        Inherits Form

        Private ReadOnly _kind As LsDialogKind
        Private ReadOnly _title As String
        Private ReadOnly _message As String
        Private ReadOnly _btnYes As LsButton
        Private ReadOnly _btnNo As LsButton
        Private ReadOnly _anim As New Timer()
        Private _animStart As DateTime
        Private _shakeOrigin As Integer
        Private _autoCloseAt As DateTime = DateTime.MaxValue
        Private _messageHeight As Integer
        Private _restTop As Integer
        Private _nativeRound As Boolean
        Private Const RisePx As Integer = 14

        Private Sub New(kind As LsDialogKind, title As String, message As String, yesText As String, noText As String)
            _kind = kind
            _title = If(title, String.Empty)
            _message = If(message, String.Empty)
            FormBorderStyle = FormBorderStyle.None
            StartPosition = FormStartPosition.Manual
            ShowInTaskbar = False
            KeyPreview = True
            BackColor = Theme.White
            Font = Theme.Body
            AutoScaleMode = AutoScaleMode.None
            DoubleBuffered = True
            Opacity = 0

            Dim w = Theme.Dpi(460)
            Dim textW = w - Theme.Dpi(64)
            _messageHeight = If(_message.Length > 0, Gfx.MeasureParagraph(_message, Theme.Body, textW).Height, 0)
            Dim titleH = Gfx.MeasureParagraph(_title, Theme.TitleSmall, textW).Height
            Dim h = Theme.Dpi(32 + 48 + 14 + 18 + 8) + titleH + Theme.Dpi(8) + _messageHeight + Theme.Dpi(28 + 40 + 28)
            ClientSize = New Size(w, h)

            _btnYes = New LsButton With {.Text = yesText, .Kind = LsButtonKind.Primary}
            _btnYes.Width = _btnYes.PreferredWidth()
            _btnYes.Location = New Point(w - Theme.Dpi(32) - _btnYes.Width, h - Theme.Dpi(28) - _btnYes.Height)
            AddHandler _btnYes.Click, Sub(s, e) Finish(DialogResult.OK)
            Controls.Add(_btnYes)

            If noText IsNot Nothing Then
                _btnNo = New LsButton With {.Text = noText, .Kind = LsButtonKind.Secondary}
                _btnNo.Width = _btnNo.PreferredWidth()
                _btnNo.Location = New Point(_btnYes.Left - Theme.Dpi(10) - _btnNo.Width, _btnYes.Top)
                AddHandler _btnNo.Click, Sub(s, e) Finish(DialogResult.Cancel)
                Controls.Add(_btnNo)
            End If

            _anim.Interval = Theme.FrameMs
            AddHandler _anim.Tick, AddressOf AnimTick
        End Sub

        Private ReadOnly Property Caption As String
            Get
                Select Case _kind
                    Case LsDialogKind.Success : Return "D O N E"
                    Case LsDialogKind.Warning : Return "W A R N I N G"
                    Case LsDialogKind.Error : Return "S O M E T H I N G   W E N T   W R O N G"
                    Case LsDialogKind.Confirm : Return "P L E A S E   C O N F I R M"
                    Case Else : Return "N O T E"
                End Select
            End Get
        End Property

        Private ReadOnly Property KindGlyph As String
            Get
                Select Case _kind
                    Case LsDialogKind.Success : Return Glyphs.Check
                    Case LsDialogKind.Warning : Return Glyphs.Warning
                    Case LsDialogKind.Error : Return Glyphs.Cancel
                    Case LsDialogKind.Confirm : Return Glyphs.Info
                    Case Else : Return Glyphs.Info
                End Select
            End Get
        End Property

        Private Sub Finish(result As DialogResult)
            DialogResult = result
            Close()
        End Sub

        Protected Overrides Sub OnHandleCreated(e As EventArgs)
            MyBase.OnHandleCreated(e)
            _nativeRound = Gfx.RoundWindow(Me, Theme.Dpi(Theme.Radius))
        End Sub

        Protected Overrides Sub OnShown(e As EventArgs)
            MyBase.OnShown(e)
            _shakeOrigin = Left
            _restTop = Top
            Top = _restTop + Theme.Dpi(RisePx)
            _animStart = DateTime.Now
            ' A plain "Done" closes itself; a success that offers a choice waits for the user.
            If _kind = LsDialogKind.Success AndAlso _btnNo Is Nothing Then _autoCloseAt = DateTime.Now.AddMilliseconds(Theme.SuccessAutoCloseMs)
            If _btnNo IsNot Nothing Then _btnNo.Focus() Else _btnYes.Focus()
            _anim.Start()
        End Sub

        Private Sub AnimTick(sender As Object, e As EventArgs)
            Dim ms = (DateTime.Now - _animStart).TotalMilliseconds
            Dim t0 = Theme.EaseOut(ms / Theme.OpenMs)
            Opacity = t0
            Top = _restTop + CInt(Theme.Dpi(RisePx) * (1 - t0))
            If _kind = LsDialogKind.Error AndAlso ms < Theme.OpenMs + Theme.ShakeMs AndAlso ms > Theme.OpenMs Then
                Dim t = (ms - Theme.OpenMs) / Theme.ShakeMs
                Left = _shakeOrigin + CInt(Math.Sin(t * Math.PI * 6) * Theme.Dpi(8) * (1 - t))
            ElseIf _kind = LsDialogKind.Error Then
                Left = _shakeOrigin
            End If
            If DateTime.Now >= _autoCloseAt Then
                Finish(DialogResult.OK)
            ElseIf ms > Theme.OpenMs + Theme.ShakeMs AndAlso _autoCloseAt = DateTime.MaxValue Then
                _anim.Stop()
                Opacity = 1
            End If
            If _autoCloseAt <> DateTime.MaxValue Then Invalidate(New Rectangle(0, ClientSize.Height - Theme.Dpi(4), ClientSize.Width, Theme.Dpi(4)))
        End Sub

        Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
            MyBase.OnKeyDown(e)
            If e.KeyCode = Keys.Escape Then
                Finish(If(_btnNo IsNot Nothing, DialogResult.Cancel, DialogResult.OK))
                e.Handled = True
            End If
        End Sub

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            Dim w = ClientSize.Width, h = ClientSize.Height
            ' Errors and warnings keep heavier viewfinder corners, so weight (not color) signals severity.
            Gfx.PopupFrame(g, ClientSize, _nativeRound, _kind = LsDialogKind.Error OrElse _kind = LsDialogKind.Warning)

            Dim x = Theme.Dpi(32)
            Dim y = Theme.Dpi(32)
            Dim circle As New Rectangle(x, y, Theme.Dpi(48), Theme.Dpi(48))
            Dim halo = Theme.DpiF(5)
            Using b As New SolidBrush(Theme.Snow)
                g.FillEllipse(b, circle.X - halo, circle.Y - halo, circle.Width + halo * 2, circle.Height + halo * 2)
            End Using
            Using path As New Drawing2D.GraphicsPath()
                path.AddEllipse(circle)
                Using b As New Drawing2D.LinearGradientBrush(circle, Theme.InkDeep, Theme.InkLift, Drawing2D.LinearGradientMode.ForwardDiagonal)
                    g.FillPath(b, path)
                End Using
            End Using
            Gfx.Glyph(g, KindGlyph, 16.0F, Color.White, circle)
            y += Theme.Dpi(48 + 14)
            Gfx.Text(g, Caption, Theme.Caption, Theme.Slate, New Rectangle(x, y, w - x * 2, Theme.Dpi(18)))
            y += Theme.Dpi(18 + 8)
            Dim textW = w - Theme.Dpi(64)
            Dim titleH = Gfx.MeasureParagraph(_title, Theme.TitleSmall, textW).Height
            Gfx.Paragraph(g, _title, Theme.TitleSmall, Theme.Ink, New Rectangle(x, y, textW, titleH))
            y += titleH + Theme.Dpi(8)
            If _message.Length > 0 Then Gfx.Paragraph(g, _message, Theme.Body, Theme.Charcoal, New Rectangle(x, y, textW, _messageHeight))

            If _kind = LsDialogKind.Success AndAlso _autoCloseAt <> DateTime.MaxValue Then
                ' Shutter-style countdown line along the bottom edge.
                Dim remaining = (_autoCloseAt - DateTime.Now).TotalMilliseconds / Theme.SuccessAutoCloseMs
                Dim lw = CInt(w * Math.Max(0, Math.Min(1, remaining)))
                Using b As New SolidBrush(Theme.Ink)
                    g.FillRectangle(b, 0, h - Theme.Dpi(3), lw, Theme.Dpi(3))
                End Using
            End If
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then _anim.Dispose()
            MyBase.Dispose(disposing)
        End Sub

        ' ---------------------------------------------------------------- public API
        Private Shared Function Run(owner As IWin32Window, kind As LsDialogKind, title As String, message As String, yesText As String, noText As String) As DialogResult
            Dim ownerForm = TryCast(owner, Form)
            If ownerForm Is Nothing Then ownerForm = Form.ActiveForm
            Using dlg As New LsDialog(kind, title, message, yesText, noText)
                Dim area = If(ownerForm IsNot Nothing AndAlso ownerForm.Visible, ownerForm.Bounds, Screen.PrimaryScreen.WorkingArea)
                dlg.Location = New Point(area.Left + (area.Width - dlg.Width) \ 2, area.Top + (area.Height - dlg.Height) \ 2)
                Dim overlay As DimOverlay = Nothing
                If ownerForm IsNot Nothing AndAlso ownerForm.Visible AndAlso ownerForm.WindowState <> FormWindowState.Minimized Then
                    overlay = New DimOverlay(ownerForm)
                    overlay.Show(ownerForm)
                End If
                Try
                    Dim dialogOwner As IWin32Window = If(overlay IsNot Nothing, CType(overlay, IWin32Window), ownerForm)
                    Return dlg.ShowDialog(dialogOwner)
                Finally
                    If overlay IsNot Nothing Then
                        overlay.Close()
                        overlay.Dispose()
                    End If
                    If ownerForm IsNot Nothing AndAlso Not ownerForm.IsDisposed Then ownerForm.Activate()
                End Try
            End Using
        End Function

        Public Shared Sub Info(owner As IWin32Window, title As String, Optional message As String = Nothing)
            Run(owner, LsDialogKind.Info, title, message, "OK", Nothing)
        End Sub

        Public Shared Sub Success(owner As IWin32Window, title As String, Optional message As String = Nothing)
            Run(owner, LsDialogKind.Success, title, message, "OK", Nothing)
        End Sub

        ''' <summary>A success that stays open until the user picks; True when they pick <paramref name="yesText"/>.</summary>
        Public Shared Function SuccessChoice(owner As IWin32Window, title As String, message As String, yesText As String, noText As String) As Boolean
            Return Run(owner, LsDialogKind.Success, title, message, yesText, noText) = DialogResult.OK
        End Function

        Public Shared Sub Warning(owner As IWin32Window, title As String, Optional message As String = Nothing)
            Run(owner, LsDialogKind.Warning, title, message, "OK", Nothing)
        End Sub

        Public Shared Sub [Error](owner As IWin32Window, title As String, Optional message As String = Nothing)
            Run(owner, LsDialogKind.Error, title, message, "OK", Nothing)
        End Sub

        ''' <summary>True when the user picks <paramref name="yesText"/>. The safe choice has focus first.</summary>
        Public Shared Function Confirm(owner As IWin32Window, title As String, message As String, Optional yesText As String = "Yes", Optional noText As String = "Cancel") As Boolean
            Return Run(owner, LsDialogKind.Confirm, title, message, yesText, noText) = DialogResult.OK
        End Function

    End Class

    ''' <summary>Dark translucent layer laid over a window while a dialog is open.</summary>
    Public NotInheritable Class DimOverlay
        Inherits Form

        Public Sub New(owner As Form)
            FormBorderStyle = FormBorderStyle.None
            ShowInTaskbar = False
            StartPosition = FormStartPosition.Manual
            BackColor = Theme.Ink
            Opacity = 0.42
            Bounds = owner.RectangleToScreen(owner.ClientRectangle)
        End Sub

        Protected Overrides ReadOnly Property ShowWithoutActivation As Boolean
            Get
                Return True
            End Get
        End Property

    End Class

End Namespace
