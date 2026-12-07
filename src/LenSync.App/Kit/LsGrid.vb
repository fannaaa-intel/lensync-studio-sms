Option Strict On
Option Explicit On
Option Infer On

Imports System.ComponentModel

Namespace Kit

    ''' <summary>
    ''' DataGridView in the kit style (<see cref="LsGridStyle"/>), double-buffered, read-only, full-row select.
    ''' Enter or double-click raises <see cref="RowActivated"/>. When empty it shows <see cref="EmptyText"/>.
    ''' Rows carry their item in Row.Tag.
    ''' </summary>
    Public Class LsGrid
        Inherits DataGridView

        Private _emptyText As String = "Nothing here yet."

        Public Event RowActivated As EventHandler

        Public Sub New()
            DoubleBuffered = True
            LsGridStyle.Apply(Me)
            StandardTab = True
        End Sub

        <DefaultValue("Nothing here yet.")>
        Public Property EmptyText As String
            Get
                Return _emptyText
            End Get
            Set(value As String)
                _emptyText = If(value, String.Empty)
                Invalidate()
            End Set
        End Property

        ''' <summary>Adds a text column. <paramref name="weight"/> sets its share of the width.</summary>
        Public Function AddColumn(name As String, header As String, weight As Single, Optional alignRight As Boolean = False) As DataGridViewTextBoxColumn
            Dim c As New DataGridViewTextBoxColumn With {
                .Name = name, .HeaderText = header.ToUpperInvariant(), .FillWeight = weight,
                .SortMode = DataGridViewColumnSortMode.NotSortable, .ReadOnly = True}
            If alignRight Then
                c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
                c.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight
            End If
            Columns.Add(c)
            Return c
        End Function

        ''' <summary>The Tag of the selected row, or Nothing.</summary>
        Public ReadOnly Property SelectedItem As Object
            Get
                ' SelectionChanged fires before CurrentRow moves, so read the selected row first.
                If SelectedRows.Count > 0 Then Return SelectedRows(0).Tag
                Return If(CurrentRow Is Nothing, Nothing, CurrentRow.Tag)
            End Get
        End Property

        ''' <summary>Selects the row whose Tag matches; returns False when not found.</summary>
        Public Function SelectWhere(match As Func(Of Object, Boolean)) As Boolean
            For Each row As DataGridViewRow In Rows
                If row.Tag IsNot Nothing AndAlso match(row.Tag) Then
                    CurrentCell = row.Cells(0)
                    row.Selected = True
                    If Not row.Displayed Then FirstDisplayedScrollingRowIndex = row.Index
                    Return True
                End If
            Next
            Return False
        End Function

        Protected Overrides Function ProcessDialogKey(keyData As Keys) As Boolean
            If keyData = Keys.Enter AndAlso CurrentRow IsNot Nothing Then
                RaiseEvent RowActivated(Me, EventArgs.Empty)
                Return True
            End If
            Return MyBase.ProcessDialogKey(keyData)
        End Function

        Protected Overrides Function ProcessDataGridViewKey(e As KeyEventArgs) As Boolean
            If e.KeyCode = Keys.Enter AndAlso CurrentRow IsNot Nothing Then
                RaiseEvent RowActivated(Me, EventArgs.Empty)
                Return True
            End If
            Return MyBase.ProcessDataGridViewKey(e)
        End Function

        Protected Overrides Sub OnCellDoubleClick(e As DataGridViewCellEventArgs)
            MyBase.OnCellDoubleClick(e)
            If e.RowIndex >= 0 Then RaiseEvent RowActivated(Me, EventArgs.Empty)
        End Sub

        ' ---------------------------------------------------------------- hover and selection marker
        Private _hoverRow As Integer = -1

        Protected Overrides Sub OnCellMouseEnter(e As DataGridViewCellEventArgs)
            MyBase.OnCellMouseEnter(e)
            SetHoverRow(e.RowIndex)
        End Sub

        Protected Overrides Sub OnMouseLeave(e As EventArgs)
            MyBase.OnMouseLeave(e)
            SetHoverRow(-1)
        End Sub

        Private Sub SetHoverRow(i As Integer)
            If i = _hoverRow Then Return
            Dim old = _hoverRow
            _hoverRow = i
            If old >= 0 AndAlso old < Rows.Count Then InvalidateRow(old)
            If i >= 0 AndAlso i < Rows.Count Then InvalidateRow(i)
        End Sub

        Protected Overrides Sub OnCellFormatting(e As DataGridViewCellFormattingEventArgs)
            MyBase.OnCellFormatting(e)
            If e.RowIndex >= 0 AndAlso e.RowIndex = _hoverRow AndAlso e.CellStyle.BackColor = Theme.White Then e.CellStyle.BackColor = Theme.RowHover
        End Sub

        Protected Overrides Sub OnRowPostPaint(e As DataGridViewRowPostPaintEventArgs)
            MyBase.OnRowPostPaint(e)
            If (e.State And DataGridViewElementStates.Selected) = 0 Then Return
            ' Gold bar on the left edge marks the current pick (gold means focus).
            Dim barW = Theme.Dpi(4)
            Using b As New SolidBrush(Theme.Gold)
                e.Graphics.FillRectangle(b, e.RowBounds.Left, e.RowBounds.Top + Theme.Dpi(6), barW, e.RowBounds.Height - Theme.Dpi(12))
            End Using
        End Sub

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            MyBase.OnPaint(e)
            If Rows.Count = 0 AndAlso _emptyText.Length > 0 Then
                ' Friendly empty state: a soft disc with the lens glyph above the message.
                Dim g = e.Graphics
                Gfx.HighQuality(g)
                Dim d = Theme.Dpi(56)
                Dim top = ColumnHeadersHeight + Theme.Dpi(36)
                Dim disc As New Rectangle((Width - d) \ 2, top, d, d)
                Using b As New SolidBrush(Theme.Snow)
                    g.FillEllipse(b, disc)
                End Using
                Gfx.Glyph(g, Glyphs.Search, 16.0F, Theme.Silver, disc)
                Dim r As New Rectangle(0, disc.Bottom + Theme.Dpi(14), Width, Theme.Dpi(40))
                Gfx.Text(g, _emptyText, Theme.Body, Theme.Slate, r, TextFormatFlags.HorizontalCenter Or TextFormatFlags.Top)
            End If
        End Sub

        ''' <summary>Draws an Active/Inactive style pill in a cell (one hue: filled vs outlined).</summary>
        Public Shared Sub PaintPill(e As DataGridViewCellPaintingEventArgs, text As String, filled As Boolean)
            e.PaintBackground(e.CellBounds, (e.State And DataGridViewElementStates.Selected) <> 0)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            Dim selected = (e.State And DataGridViewElementStates.Selected) <> 0
            Dim w = Gfx.MeasureLine(text, Theme.Caption).Width + Theme.Dpi(20)
            Dim h = Theme.Dpi(22)
            Dim r As New RectangleF(e.CellBounds.Left + Theme.Dpi(12), e.CellBounds.Top + (e.CellBounds.Height - h) / 2.0F, w, h)
            Dim fore As Color
            ' Selected rows are a light tint now, so pills keep their normal look on them.
            If filled Then
                Gfx.FillRounded(g, Theme.Ink, r, h / 2.0F)
                fore = Color.White
            Else
                Gfx.DrawRounded(g, Theme.Silver, r, h / 2.0F, Theme.DpiF(1), dashed:=True)
                fore = Theme.Slate
            End If
            Gfx.Text(g, text, Theme.Caption, fore, Rectangle.Round(r), TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter)
            e.Handled = True
        End Sub

    End Class

End Namespace
