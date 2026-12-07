Option Strict On
Option Explicit On
Option Infer On

Namespace Kit

    ''' <summary>
    ''' Applies the kit's table look to a DataGridView: no grid lines except row hairlines, roomy rows, caps
    ''' header in white on a navy band, navy selection. Lists from Sprint 2 on use it.
    ''' </summary>
    Public NotInheritable Class LsGridStyle

        Private Sub New()
        End Sub

        Public Shared Sub Apply(dgv As DataGridView)
            dgv.BorderStyle = BorderStyle.None
            dgv.BackgroundColor = Theme.White
            dgv.GridColor = Theme.Mist
            dgv.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal
            dgv.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None
            dgv.EnableHeadersVisualStyles = False
            dgv.RowHeadersVisible = False
            dgv.AllowUserToAddRows = False
            dgv.AllowUserToDeleteRows = False
            dgv.AllowUserToResizeRows = False
            dgv.ReadOnly = True
            dgv.MultiSelect = False
            dgv.SelectionMode = DataGridViewSelectionMode.FullRowSelect
            dgv.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
            dgv.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing
            dgv.ColumnHeadersHeight = Theme.Dpi(44)
            dgv.RowTemplate.Height = Theme.Dpi(46)
            dgv.ScrollBars = ScrollBars.Vertical

            With dgv.ColumnHeadersDefaultCellStyle
                .BackColor = Theme.Ink
                .ForeColor = Theme.OnInkMuted
                .Font = Theme.Caption
                .SelectionBackColor = Theme.Ink
                .SelectionForeColor = Theme.OnInkMuted
                .Padding = New Padding(Theme.Dpi(16), 0, Theme.Dpi(12), 0)
            End With
            ' Selection is a light navy tint with navy text (a gold bar marks it, see LsGrid), not a solid block.
            With dgv.DefaultCellStyle
                .BackColor = Theme.White
                .ForeColor = Theme.Ink
                .Font = Theme.Body
                .SelectionBackColor = Theme.RowSelected
                .SelectionForeColor = Theme.Ink
                .Padding = New Padding(Theme.Dpi(16), 0, Theme.Dpi(12), 0)
            End With
            dgv.AlternatingRowsDefaultCellStyle.BackColor = Theme.White
        End Sub

    End Class

End Namespace
