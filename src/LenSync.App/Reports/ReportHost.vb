Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.Core.Models
Imports Microsoft.Reporting.WinForms

Namespace Reports

    ''' <summary>Export formats offered by the Reports screen (PLAN.md §6.6: PDF, Excel and Word).</summary>
    Public Enum ExportFormat
        Pdf
        Excel
        Word
    End Enum

    ''' <summary>
    ''' Binds a Core <see cref="ReportData"/> to its embedded RDLC (Reports/*.rdlc): datasets by name and the
    ''' common parameters (studio, title, subtitle, summary, printed-by). Used by the on-screen viewer and by
    ''' exports, so both always show the same thing.
    ''' </summary>
    Public NotInheritable Class ReportHost

        Private Sub New()
        End Sub

        Public Shared Function ResourceName(kind As ReportKind) As String
            Return $"LenSync.App.{kind}.rdlc"
        End Function

        ''' <summary>Loads the layout and data into <paramref name="report"/> (a viewer's LocalReport or a new one).</summary>
        Public Shared Sub Bind(report As LocalReport, data As ReportData)
            If data Is Nothing Then Throw New ArgumentNullException(NameOf(data))
            Using s = GetType(ReportHost).Assembly.GetManifestResourceStream(ResourceName(data.Kind))
                If s Is Nothing Then Throw New InvalidOperationException("The report layout is missing from the program: " & data.Kind.ToString())
                report.LoadReportDefinition(s)
            End Using
            report.DataSources.Clear()
            For Each kv In data.DataSets
                report.DataSources.Add(New ReportDataSource(kv.Key, kv.Value))
            Next
            Dim p As New List(Of ReportParameter) From {
                New ReportParameter("StudioName", data.StudioName),
                New ReportParameter("ReportTitle", data.Title),
                New ReportParameter("ReportSubtitle", data.Subtitle),
                New ReportParameter("SummaryText", data.SummaryText),
                New ReportParameter("PrintedText", data.PrintedText)}
            For Each kv In data.ExtraParameters
                p.Add(New ReportParameter(kv.Key, kv.Value))
            Next
            report.SetParameters(p)
            report.DisplayName = data.FileStem
        End Sub

        Public Shared Function RenderFormat(f As ExportFormat) As String
            Select Case f
                Case ExportFormat.Excel : Return "EXCELOPENXML"
                Case ExportFormat.Word : Return "WORDOPENXML"
                Case Else : Return "PDF"
            End Select
        End Function

        Public Shared Function Extension(f As ExportFormat) As String
            Select Case f
                Case ExportFormat.Excel : Return ".xlsx"
                Case ExportFormat.Word : Return ".docx"
                Case Else : Return ".pdf"
            End Select
        End Function

        Public Shared Function FilterText(f As ExportFormat) As String
            Select Case f
                Case ExportFormat.Excel : Return "Excel workbook (*.xlsx)|*.xlsx"
                Case ExportFormat.Word : Return "Word document (*.docx)|*.docx"
                Case Else : Return "PDF document (*.pdf)|*.pdf"
            End Select
        End Function

        ''' <summary>The report as a file in <paramref name="format"/>.</summary>
        Public Shared Function Export(data As ReportData, format As ExportFormat) As Byte()
            Using report As New LocalReport()
                Bind(report, data)
                Return report.Render(RenderFormat(format))
            End Using
        End Function

    End Class

End Namespace
