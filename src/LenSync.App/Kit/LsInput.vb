Option Strict On
Option Explicit On
Option Infer On

Imports System.ComponentModel
Imports System.Runtime.InteropServices

Namespace Kit

    ''' <summary>
    ''' Labeled text field: label row, bordered box (optional leading glyph, show/hide for passwords) and a
    ''' message row for hints or inline errors. Errors draw a heavy black border, an error glyph and a small
    ''' shake, and clear as soon as the user types (CLAUDE.md: inline validation, no pop-ups).
    ''' </summary>
    <DefaultEvent("ValueChanged")>
    Public Class LsInput
        Inherits UserControl

        Private Const EM_SETCUEBANNER As Integer = &H1501

        <DllImport("user32.dll", CharSet:=CharSet.Unicode)>
        Private Shared Function SendMessage(hWnd As IntPtr, msg As Integer, wParam As IntPtr, lParam As String) As IntPtr
        End Function

        Private ReadOnly _box As New TextBox()
        Private _label As String = String.Empty
        Private _required As Boolean
        Private _placeholder As String = String.Empty
        Private _glyph As String = String.Empty
        Private _isPassword As Boolean
        Private _revealed As Boolean
        Private _hint As String = String.Empty
        Private _error As String = String.Empty
        Private _hover As Boolean
        Private _revealHover As Boolean
        Private _multiline As Boolean
        Private _boxHeight96 As Integer = Theme.InputHeight
        Private ReadOnly _shake As New Timer()
        Private _shakeStart As DateTime
        Private _shakeOrigin As Integer

        Public Event ValueChanged As EventHandler

        Public Sub New()
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or ControlStyles.UserPaint, True)
            BackColor = Theme.White
            Font = Theme.Body
            _box.BorderStyle = BorderStyle.None
            _box.Font = Theme.Body
            _box.ForeColor = Theme.Ink
            _box.BackColor = Theme.White
            Controls.Add(_box)
            AddHandler _box.TextChanged, Sub(s, e)
                                             If _error.Length > 0 Then ClearError()
                                             RaiseEvent ValueChanged(Me, EventArgs.Empty)
                                         End Sub
            ' GotFocus/LostFocus, not Enter/Leave: Enter fires before the box is focused.
            AddHandler _box.GotFocus, Sub(s, e) SyncBoxColor()
            AddHandler _box.LostFocus, Sub(s, e) SyncBoxColor()
            _box.BackColor = Theme.InputFill
            AddHandler _box.MouseEnter, Sub(s, e)
                                            If Not _hover Then
                                                _hover = True
                                                SyncBoxColor()
                                            End If
                                        End Sub
            AddHandler _box.MouseLeave, Sub(s, e)
                                            If Not ClientRectangle.Contains(PointToClient(Cursor.Position)) Then
                                                _hover = False
                                                _revealHover = False
                                                SyncBoxColor()
                                            End If
                                        End Sub
            AddHandler _box.HandleCreated, Sub(s, e) ApplyCue()
            AddHandler _box.KeyDown, AddressOf BoxKeyDown
            _shake.Interval = Theme.FrameMs
            AddHandler _shake.Tick, AddressOf ShakeTick
            Height = PreferredFieldHeight()
            Width = Theme.Dpi(320)
        End Sub

        ''' <summary>The inner text box takes the field's fill: soft grey at rest, white when hovered, focused or in error.</summary>
        Private Sub SyncBoxColor()
            Dim c = If(_box.ReadOnly, Theme.Snow, If(_box.Focused OrElse _hover OrElse _error.Length > 0, Theme.White, Theme.InputFill))
            If _box.BackColor <> c Then _box.BackColor = c
            Invalidate()
        End Sub

        ' ---------------------------------------------------------------- properties
        Public Property LabelText As String
            Get
                Return _label
            End Get
            Set(value As String)
                _label = If(value, String.Empty)
                Height = PreferredFieldHeight()
                Invalidate()
            End Set
        End Property

        Public Property Required As Boolean
            Get
                Return _required
            End Get
            Set(value As Boolean)
                _required = value
                Invalidate()
            End Set
        End Property

        Public Property Placeholder As String
            Get
                Return _placeholder
            End Get
            Set(value As String)
                _placeholder = If(value, String.Empty)
                ApplyCue()
            End Set
        End Property

        Public Property Glyph As String
            Get
                Return _glyph
            End Get
            Set(value As String)
                _glyph = If(value, String.Empty)
                LayoutBox()
                Invalidate()
            End Set
        End Property

        ''' <summary>Masks the text and shows an eye glyph that toggles show/hide.</summary>
        Public Property IsPassword As Boolean
            Get
                Return _isPassword
            End Get
            Set(value As Boolean)
                _isPassword = value
                _box.UseSystemPasswordChar = value AndAlso Not _revealed
                LayoutBox()
                Invalidate()
            End Set
        End Property

        ''' <summary>Multi-line text area (notes, descriptions). Enter adds a new line; height is <see cref="BoxHeight96"/>.</summary>
        Public Property Multiline As Boolean
            Get
                Return _multiline
            End Get
            Set(value As Boolean)
                _multiline = value
                _box.Multiline = value
                _box.AcceptsReturn = value
                _box.WordWrap = True
                If value AndAlso _boxHeight96 = Theme.InputHeight Then _boxHeight96 = 96
                Height = PreferredFieldHeight()
                LayoutBox()
                Invalidate()
            End Set
        End Property

        ''' <summary>Height of the bordered box at 96 dpi (40 for one line).</summary>
        Public Property BoxHeight96 As Integer
            Get
                Return _boxHeight96
            End Get
            Set(value As Integer)
                _boxHeight96 = Math.Max(Theme.InputHeight, value)
                Height = PreferredFieldHeight()
                LayoutBox()
                Invalidate()
            End Set
        End Property

        ''' <summary>Grey help text under the box (hidden while an error shows).</summary>
        Public Property HintText As String
            Get
                Return _hint
            End Get
            Set(value As String)
                _hint = If(value, String.Empty)
                Invalidate()
            End Set
        End Property

        Public Property MaxLength As Integer
            Get
                Return _box.MaxLength
            End Get
            Set(value As Integer)
                _box.MaxLength = value
            End Set
        End Property

        Public Property [ReadOnly] As Boolean
            Get
                Return _box.ReadOnly
            End Get
            Set(value As Boolean)
                _box.ReadOnly = value
                SyncBoxColor()
            End Set
        End Property

        <Browsable(True), DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)>
        Public Overrides Property Text As String
            Get
                Return _box.Text
            End Get
            Set(value As String)
                _box.Text = value
            End Set
        End Property

        Public ReadOnly Property HasError As Boolean
            Get
                Return _error.Length > 0
            End Get
        End Property

        Public ReadOnly Property InnerBox As TextBox
            Get
                Return _box
            End Get
        End Property

        ''' <summary>Total height for label + box + message row at the current DPI.</summary>
        Public Function PreferredFieldHeight() As Integer
            Dim h = Theme.Dpi(_boxHeight96) + Theme.Dpi(Theme.FieldErrorHeight)
            If _label.Length > 0 Then h += Theme.Dpi(Theme.FieldLabelHeight)
            Return h
        End Function

        ' ---------------------------------------------------------------- errors
        Public Sub SetError(message As String, Optional shake As Boolean = True)
            _error = If(message, String.Empty)
            SyncBoxColor()
            If shake AndAlso _error.Length > 0 AndAlso Not _shake.Enabled Then
                _shakeOrigin = Left
                _shakeStart = DateTime.Now
                _shake.Start()
            End If
        End Sub

        Public Sub ClearError()
            If _error.Length = 0 Then Return
            _error = String.Empty
            SyncBoxColor()
        End Sub

        Public Sub SelectAll()
            _box.Focus()
            _box.SelectAll()
        End Sub

        Protected Overrides Sub OnGotFocus(e As EventArgs)
            MyBase.OnGotFocus(e)
            _box.Focus()
        End Sub

        Private Sub ShakeTick(sender As Object, e As EventArgs)
            Dim t = (DateTime.Now - _shakeStart).TotalMilliseconds / Theme.ShakeMs
            If t >= 1 Then
                _shake.Stop()
                Left = _shakeOrigin
                Return
            End If
            Left = _shakeOrigin + CInt(Math.Sin(t * Math.PI * 6) * Theme.Dpi(6) * (1 - t))
        End Sub

        ' ---------------------------------------------------------------- layout
        Private ReadOnly Property BoxRect As Rectangle
            Get
                Dim top = If(_label.Length > 0, Theme.Dpi(Theme.FieldLabelHeight), 0)
                Return New Rectangle(0, top, Width - 1, Theme.Dpi(_boxHeight96))
            End Get
        End Property

        Private ReadOnly Property RevealRect As Rectangle
            Get
                Dim b = BoxRect
                Return New Rectangle(b.Right - Theme.Dpi(40), b.Top, Theme.Dpi(40), b.Height)
            End Get
        End Property

        Private Sub LayoutBox()
            Dim b = BoxRect
            Dim padL = Theme.Dpi(12) + If(_glyph.Length > 0, Theme.Dpi(26), 0)
            Dim padR = Theme.Dpi(12) + If(_isPassword, Theme.Dpi(30), 0)
            _box.Width = Math.Max(Theme.Dpi(20), b.Width - padL - padR)
            If _multiline Then
                _box.Location = New Point(padL, b.Top + Theme.Dpi(10))
                _box.Height = b.Height - Theme.Dpi(20)
            Else
                _box.Location = New Point(padL, b.Top + (b.Height - _box.Height) \ 2)
            End If
        End Sub

        Protected Overrides Sub OnLayout(e As LayoutEventArgs)
            MyBase.OnLayout(e)
            LayoutBox()
        End Sub

        Private Sub ApplyCue()
            If _box.IsHandleCreated Then SendMessage(_box.Handle, EM_SETCUEBANNER, New IntPtr(1), _placeholder)
        End Sub

        Private Sub BoxKeyDown(sender As Object, e As KeyEventArgs)
            ' Ctrl+Backspace deletes a word, as people expect; the plain TextBox types a box character.
            If e.Control AndAlso e.KeyCode = Keys.Back Then
                e.SuppressKeyPress = True
                Dim pos = _box.SelectionStart
                Dim s = _box.Text.Substring(0, pos).TrimEnd()
                Dim cut = s.LastIndexOf(" "c) + 1
                _box.Text = _box.Text.Substring(0, cut) & _box.Text.Substring(pos)
                _box.SelectionStart = cut
            End If
        End Sub

        ' ---------------------------------------------------------------- mouse
        Protected Overrides Sub OnMouseMove(e As MouseEventArgs)
            MyBase.OnMouseMove(e)
            Dim inBox = BoxRect.Contains(e.Location)
            Dim inReveal = _isPassword AndAlso RevealRect.Contains(e.Location)
            If inBox <> _hover OrElse inReveal <> _revealHover Then
                _hover = inBox
                _revealHover = inReveal
                Cursor = If(inReveal, Cursors.Hand, If(inBox, Cursors.IBeam, Cursors.Default))
                SyncBoxColor()
            End If
        End Sub

        Protected Overrides Sub OnMouseLeave(e As EventArgs)
            MyBase.OnMouseLeave(e)
            ' The pointer moving onto the inner text box also "leaves" this control: stay hovered then.
            If _box.ClientRectangle.Contains(_box.PointToClient(Cursor.Position)) Then Return
            _hover = False
            _revealHover = False
            SyncBoxColor()
        End Sub

        Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
            MyBase.OnMouseDown(e)
            If _isPassword AndAlso RevealRect.Contains(e.Location) Then
                _revealed = Not _revealed
                _box.UseSystemPasswordChar = Not _revealed
                _box.Focus()
                _box.SelectionStart = _box.TextLength
                Invalidate()
            ElseIf BoxRect.Contains(e.Location) Then
                _box.Focus()
            End If
        End Sub

        ' ---------------------------------------------------------------- paint
        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            g.Clear(If(Parent IsNot Nothing, Parent.BackColor, Theme.White))

            If _label.Length > 0 Then
                Dim lr As New Rectangle(0, 0, Width, Theme.Dpi(Theme.FieldLabelHeight) - Theme.Dpi(4))
                Dim labelText = _label & If(_required, " *", "")
                Gfx.Text(g, labelText, Theme.Label, Theme.Charcoal, lr, TextFormatFlags.Left Or TextFormatFlags.Bottom)
            End If

            Dim b = BoxRect
            Dim focused = _box.Focused
            Dim radius = Theme.DpiF(Theme.RadiusSmall)
            Dim fill = If(_box.ReadOnly, Theme.Snow, If(focused OrElse HasError, Theme.White, If(_hover, Theme.White, Theme.InputFill)))
            If focused AndAlso Not HasError Then
                ' Gold focus halo (gold means focus), then the white box inside it.
                Gfx.FillRounded(g, Theme.FocusHalo, b, radius)
                Dim ring = Theme.DpiF(3)
                Dim inner As New RectangleF(b.X + ring, b.Y + ring, b.Width - ring * 2, b.Height - ring * 2)
                Gfx.FillRounded(g, fill, inner, radius - ring / 2)
                Gfx.DrawRounded(g, Theme.GoldDeep, inner, radius - ring / 2, Theme.DpiF(1.25F))
            Else
                Gfx.FillRounded(g, fill, b, radius)
                Dim borderColor = If(HasError, Theme.Ink, If(_hover, Theme.Slate, Theme.Mist))
                Dim borderWidth = If(HasError, Theme.DpiF(2), Theme.DpiF(1.25F))
                Gfx.DrawRounded(g, borderColor, b, radius, borderWidth)
            End If

            If _glyph.Length > 0 Then
                Gfx.Glyph(g, _glyph, 10.5F, If(focused, Theme.Ink, Theme.Slate), New Rectangle(b.Left + Theme.Dpi(10), b.Top, Theme.Dpi(20), b.Height))
            End If
            If _isPassword Then
                Gfx.Glyph(g, If(_revealed, Glyphs.Hide, Glyphs.View), 11.0F, If(_revealHover, Theme.Ink, Theme.Slate), RevealRect)
            End If

            Dim mr As New Rectangle(0, b.Bottom + Theme.Dpi(4), Width, Theme.Dpi(Theme.FieldErrorHeight) - Theme.Dpi(4))
            If HasError Then
                Gfx.Glyph(g, Glyphs.ErrorBadge, 9.0F, Theme.Ink, New Rectangle(0, mr.Top, Theme.Dpi(16), mr.Height))
                Gfx.Text(g, _error, Theme.Label, Theme.Ink, New Rectangle(Theme.Dpi(20), mr.Top, Width - Theme.Dpi(20), mr.Height))
            ElseIf _hint.Length > 0 Then
                Gfx.Text(g, _hint, Theme.Hint, Theme.Slate, mr)
            End If
        End Sub

        Protected Overrides Sub OnParentBackColorChanged(e As EventArgs)
            MyBase.OnParentBackColorChanged(e)
            Invalidate()
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then _shake.Dispose()
            MyBase.Dispose(disposing)
        End Sub

    End Class

End Namespace
