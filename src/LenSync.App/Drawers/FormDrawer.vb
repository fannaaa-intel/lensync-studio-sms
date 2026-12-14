Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.App.Kit

Namespace Drawers

    ''' <summary>
    ''' Base for add/edit drawers: stacks fields in the body, puts a hint plus Cancel / Save in the footer.
    ''' Ctrl+S saves, Esc closes (from <see cref="LsDrawer"/>).
    ''' </summary>
    Public MustInherit Class FormDrawer
        Inherits LsDrawer

        Protected ReadOnly btnCancel As New LsButton With {.Text = "Cancel", .Kind = LsButtonKind.Secondary}
        Protected ReadOnly btnSave As New LsButton With {.Text = "Save", .Kind = LsButtonKind.Primary, .Glyph = Glyphs.Check}
        Private ReadOnly lblHint As New LsText With {.Font = Theme.Hint, .ForeColor = Theme.Slate, .TextAlign = ContentAlignment.MiddleLeft, .AutoEllipsis = False}
        Private _y As Integer

        Protected Sub New(width96 As Integer)
            Footer.Controls.AddRange(New Control() {lblHint, btnCancel, btnSave})
            ' Layout (not Resize): the footer is docked, so it can be sized before any Resize handler exists.
            AddHandler Footer.Layout, Sub(s, e) LayoutFooter()
            Width = Theme.Dpi(width96)
            AddHandler btnCancel.Click, Sub(s, e) CloseDrawer()
            AddHandler btnSave.Click, Sub(s, e) SaveClicked()
            AddHandler btnSave.TextChanged, Sub(s, e) LayoutFooter()   ' "Save changes" needs more room than "Save"
            Body.AutoScroll = True
            _y = Theme.Dpi(4)
        End Sub

        ''' <summary>A stray click beside the form must not throw away what was typed: Cancel, the X or Esc close it.</summary>
        Protected Overrides ReadOnly Property ClosesOnOutsideClick As Boolean
            Get
                Return False
            End Get
        End Property

        Protected Property FooterHint As String
            Get
                Return lblHint.Text
            End Get
            Set(value As String)
                lblHint.Text = value
            End Set
        End Property

        ''' <summary>Width available to fields inside the body.</summary>
        Protected ReadOnly Property FieldWidth As Integer
            Get
                Return Width - Theme.Dpi(Theme.Pad * 2) - Theme.Dpi(20)
            End Get
        End Property

        Protected ReadOnly Property FieldLeft As Integer
            Get
                Return Theme.Dpi(Theme.Pad)
            End Get
        End Property

        ''' <summary>Adds a control at full field width below the previous one.</summary>
        Protected Function Stack(Of T As Control)(c As T, Optional gapAfter As Integer = 2) As T
            c.Location = New Point(FieldLeft, _y)
            c.Width = FieldWidth
            Body.Controls.Add(c)
            _y += c.Height + Theme.Dpi(gapAfter)
            Return c
        End Function

        ''' <summary>Two controls side by side.</summary>
        Protected Sub StackRow(a As Control, b As Control, Optional gapAfter As Integer = 2)
            Dim gap = Theme.Dpi(14)
            Dim w = (FieldWidth - gap) \ 2
            a.Bounds = New Rectangle(FieldLeft, _y, w, a.Height)
            b.Bounds = New Rectangle(FieldLeft + w + gap, _y, FieldWidth - w - gap, b.Height)
            Body.Controls.Add(a)
            Body.Controls.Add(b)
            _y += Math.Max(a.Height, b.Height) + Theme.Dpi(gapAfter)
        End Sub

        ''' <summary>A small spaced caption ("CONTACT") between groups of fields.</summary>
        Protected Sub Section(text As String)
            _y += Theme.Dpi(6)
            Dim l As New LsText With {.Text = text.ToUpperInvariant(), .Font = Theme.Caption, .ForeColor = Theme.Slate}
            Stack(l, 6)
        End Sub

        Protected Sub Space(px As Integer)
            _y += Theme.Dpi(px)
        End Sub

        Protected ReadOnly Property CurrentY As Integer
            Get
                Return _y
            End Get
        End Property

        ''' <summary>Moves every control at or below <paramref name="fromY"/> by <paramref name="delta"/> (a notice appeared).</summary>
        Protected Sub ShiftBelow(fromY As Integer, delta As Integer)
            If delta = 0 Then Return
            For Each c As Control In Body.Controls
                If c.Top >= fromY Then c.Top += delta
            Next
            _y += delta
        End Sub

        Private Sub LayoutFooter()
            Dim h = Footer.ClientSize.Height - Footer.Padding.Vertical
            Dim top = Footer.Padding.Top
            btnSave.Width = btnSave.PreferredWidth()
            btnCancel.Width = btnCancel.PreferredWidth() - Theme.Dpi(12)
            btnSave.Bounds = New Rectangle(Footer.ClientSize.Width - Footer.Padding.Right - btnSave.Width, top, btnSave.Width, h)
            btnCancel.Bounds = New Rectangle(btnSave.Left - Theme.Dpi(8) - btnCancel.Width, top, btnCancel.Width, h)
            lblHint.Bounds = New Rectangle(Footer.Padding.Left, top, Math.Max(0, btnCancel.Left - Footer.Padding.Left - Theme.Dpi(8)), h)
        End Sub

        Protected MustOverride Sub SaveClicked()

        Protected Overrides Function ProcessCmdKey(ByRef msg As Message, keyData As Keys) As Boolean
            If keyData = (Keys.Control Or Keys.S) Then
                SaveClicked()
                Return True
            End If
            Return MyBase.ProcessCmdKey(msg, keyData)
        End Function

        ''' <summary>Shows a service error on the matching input, or as a dialog when no field matches.</summary>
        Protected Sub ShowError(message As String, target As LsInput)
            If target IsNot Nothing Then
                target.SetError(message)
                target.Focus()
                Body.ScrollControlIntoView(target)
            Else
                LsDialog.Warning(FindForm(), "Not saved", message)
            End If
        End Sub

    End Class

End Namespace
