Option Strict On
Option Explicit On
Option Infer On

Imports System.IO
Imports LenSync.App.Reports
Imports LenSync.Core.Models
Imports LenSync.Core.Services
Imports Microsoft.Reporting.WinForms
Imports Microsoft.VisualStudio.TestTools.UnitTesting

''' <summary>Every report layout loads, binds and exports to PDF, Excel and Word (PLAN.md §6.6).</summary>
<TestClass>
Public Class ReportLayoutTests

    Private Shared ReadOnly Day As New DateTime(2026, 12, 5)

    Private Shared Function Appt(id As Integer, d As DateTime, h As Integer, s As AppointmentStatus, pkg As String, Optional reason As String = Nothing) As ReportAppointment
        Dim start = d.Date.AddHours(h)
        Return New ReportAppointment With {.AppointmentId = id, .RefCode = $"LS-2612-{id:D4}", .ClientId = id, .ClientName = If(id Mod 2 = 0, "Rhea Agustin", "Paolo Dela Cruz"),
            .MobileNo = "09175550140", .PackageName = pkg, .PaxCount = 2, .StartAt = start, .EndAt = start.AddMinutes(30), .Status = s,
            .CancelReason = reason, .CancelledAt = If(reason Is Nothing, CType(Nothing, DateTime?), start.AddDays(-1)), .CancelledBy = If(reason Is Nothing, Nothing, "Front Desk"),
            .Notes = If(id = 2, "Bring two outfits.", Nothing)}
    End Function

    Private Shared Function Sample(kind As ReportKind, empty As Boolean) As ReportData
        Dim appts As New List(Of ReportAppointment)
        If Not empty Then
            Dim pk = {"Family / Barkada", "Birthday Treat", "Self-Love / Solo", "Besties / Trio"}
            For i = 1 To 40
                Dim s = If(i Mod 7 = 0, AppointmentStatus.Cancelled, If(i Mod 5 = 0, AppointmentStatus.Pending, AppointmentStatus.Completed))
                appts.Add(Appt(i, Day.AddDays(i Mod 9), 9 + (i Mod 8), s, pk(i Mod 4), If(s = AppointmentStatus.Cancelled, If(i Mod 2 = 0, "Did not arrive", "Client asked to cancel"), Nothing)))
            Next
        End If
        Dim lines = appts.Where(Function(a) a.AppointmentId Mod 3 = 0).Select(Function(a) New ReportAddonLine With {.AppointmentId = a.AppointmentId, .AddonName = "Additional pax", .Qty = 2}).ToList()
        Dim snap As New ScheduleSnapshot()
        snap.Hours.AddRange(BusinessHour.Defaults())
        Dim d As ReportData
        Select Case kind
            Case ReportKind.DailySchedule : d = ReportService.BuildDailySchedule(Day, appts.Select(Function(a) RebaseToDay(a)), lines, snap)
            Case ReportKind.AppointmentSummary : d = ReportService.BuildSummary(Day, Day.AddDays(9), Nothing, appts)
            Case ReportKind.ServiceDemand : d = ReportService.BuildDemand(Day, Day.AddDays(9), appts, lines)
            Case ReportKind.Cancellations : d = ReportService.BuildCancellations(Day, Day.AddDays(9), appts)
            Case ReportKind.ClientDirectory
                Dim clients = If(empty, New List(Of ReportClient), Enumerable.Range(1, 30).Select(Function(i) New ReportClient With {
                    .ClientId = i, .FullName = $"Client {i:D2} Santos", .MobileNo = "09175550140", .Email = $"client{i}@mail.example", .SocialHandle = "client.fb",
                    .Booked = i Mod 5, .Completed = i Mod 3, .Cancelled = i Mod 2, .LastVisit = If(i Mod 3 = 0, Day, CType(Nothing, DateTime?))}).ToList())
                d = ReportService.BuildDirectory(clients.Take(If(empty, 0, 1)), appts.Take(12), Not empty, False)
            Case Else
                Dim rows = If(empty, New List(Of ReportActivity), Enumerable.Range(1, 60).Select(Function(i) New ReportActivity With {
                    .CreatedAt = Day.AddMinutes(i * 17), .UserName = If(i Mod 4 = 0, Nothing, "Carmela Soriano"),
                    .Action = If(i Mod 3 = 0, AuditActions.AppointmentCreated, AuditActions.LoginSuccess), .Entity = "appointments", .EntityId = i,
                    .Details = $"LS-2612-{i:D4} · Rhea Agustin · Family / Barkada (30 min) · Sat, Dec 5, 2:15 PM"}).ToList())
                d = ReportService.BuildActivity(Day, Day.AddDays(3), rows, False)
        End Select
        d.StudioName = "Harbor Light Photo Studio"
        d.PrintedText = "Printed Dec 2, 2026, 9:00 AM by Carmela Soriano"
        Return d
    End Function

    Private Shared Function RebaseToDay(a As ReportAppointment) As ReportAppointment
        Dim minutes = CInt((a.EndAt - a.StartAt).TotalMinutes)
        a.StartAt = Day.Date.Add(a.StartAt.TimeOfDay)
        a.EndAt = a.StartAt.AddMinutes(minutes)
        Return a
    End Function

    <TestMethod>
    Public Sub EveryReport_ExportsToPdfExcelAndWord()
        For Each kind In [Enum].GetValues(GetType(ReportKind)).Cast(Of ReportKind)()
            Dim d = Sample(kind, empty:=False)
            Dim pdf = ReportHost.Export(d, ExportFormat.Pdf)
            Assert.AreEqual("%PDF", Text.Encoding.ASCII.GetString(pdf, 0, 4), kind.ToString())
            Dim xlsx = ReportHost.Export(d, ExportFormat.Excel)
            Assert.AreEqual("PK", Text.Encoding.ASCII.GetString(xlsx, 0, 2), kind.ToString() & " xlsx")
            Dim docx = ReportHost.Export(d, ExportFormat.Word)
            Assert.AreEqual("PK", Text.Encoding.ASCII.GetString(docx, 0, 2), kind.ToString() & " docx")
        Next
    End Sub

    <TestMethod>
    Public Sub TheOnScreenViewer_RendersAReport()
        ' The Reports screen binds into a WinForms ReportViewer (toolbar hidden). Run it on an STA thread, as the app does.
        Dim pages = 0
        Dim failure As Exception = Nothing
        Dim t As New Threading.Thread(
            Sub()
                Try
                    Using f As New Windows.Forms.Form With {.ShowInTaskbar = False, .StartPosition = Windows.Forms.FormStartPosition.Manual,
                                                            .Location = New Drawing.Point(-4000, 0), .Size = New Drawing.Size(900, 700)}
                        Dim rv As New ReportViewer With {.Dock = Windows.Forms.DockStyle.Fill, .ProcessingMode = ProcessingMode.Local, .ShowToolBar = False}
                        f.Controls.Add(rv)
                        f.Show()
                        Dim done = False
                        ' Switching to print layout and refreshing cancels the first render; wait for the final one.
                        AddHandler rv.RenderingComplete, Sub(s, e)
                                                             If TypeOf e.Exception Is OperationCanceledException Then Return
                                                             If e.Exception IsNot Nothing Then failure = e.Exception
                                                             done = True
                                                         End Sub
                        ReportHost.Bind(rv.LocalReport, Sample(ReportKind.AppointmentSummary, empty:=False))
                        rv.SetDisplayMode(DisplayMode.PrintLayout)
                        rv.RefreshReport()
                        Dim until = DateTime.Now.AddSeconds(60)
                        While Not done AndAlso DateTime.Now < until
                            Windows.Forms.Application.DoEvents()
                            Threading.Thread.Sleep(20)
                        End While
                        pages = rv.GetTotalPages()
                    End Using
                Catch ex As Exception
                    failure = ex
                End Try
            End Sub)
        t.SetApartmentState(Threading.ApartmentState.STA)
        t.Start()
        t.Join()
        If failure IsNot Nothing Then Assert.Fail(failure.ToString())
        Assert.IsTrue(pages >= 1, "pages: " & pages)
    End Sub

    <TestMethod>
    Public Sub EveryReport_RendersWithNoRows()
        For Each kind In [Enum].GetValues(GetType(ReportKind)).Cast(Of ReportKind)()
            Dim pdf = ReportHost.Export(Sample(kind, empty:=True), ExportFormat.Pdf)
            Assert.IsTrue(pdf.Length > 1000, kind.ToString())
        Next
    End Sub

    <TestMethod>
    Public Sub NoReport_ShowsAPercentage()
        ' v1.7: the Share columns are gone from every layout and no summary line carries a percentage.
        For Each kind In [Enum].GetValues(GetType(ReportKind)).Cast(Of ReportKind)()
            Using s = GetType(ReportHost).Assembly.GetManifestResourceStream(ReportHost.ResourceName(kind)), r As New StreamReader(s)
                Dim layout = r.ReadToEnd()
                Assert.IsFalse(layout.Contains("ShareText") OrElse layout.Contains(">SHARE<"), kind.ToString() & " still has a Share column.")
            End Using
            Dim d = Sample(kind, empty:=False)
            Assert.IsFalse(d.SummaryText.Contains("%"), kind.ToString() & ": " & d.SummaryText)
        Next
    End Sub

    <TestMethod>
    Public Sub Layouts_FitTheirPages_WithoutWarnings()
        ' Set LENSYNC_REPORT_PREVIEW to a folder to save page 1 of each report as a PNG for a visual check.
        Dim folder = Environment.GetEnvironmentVariable("LENSYNC_REPORT_PREVIEW")
        For Each kind In [Enum].GetValues(GetType(ReportKind)).Cast(Of ReportKind)()
            Using report As New LocalReport()
                ReportHost.Bind(report, Sample(kind, empty:=False))
                Dim warnings As Warning() = Nothing
                Dim mime As String = Nothing, enc As String = Nothing, ext As String = Nothing, streams As String() = Nothing
                Dim png = report.Render("IMAGE", "<DeviceInfo><OutputFormat>PNG</OutputFormat><DpiX>96</DpiX><DpiY>96</DpiY><StartPage>1</StartPage><EndPage>1</EndPage></DeviceInfo>",
                                        mime, enc, ext, streams, warnings)
                Assert.IsTrue(png.Length > 1000)
                Assert.AreEqual(0, warnings.Length, kind.ToString() & ": " & String.Join("; ", warnings.Select(Function(w) w.Message)))
                If Not String.IsNullOrWhiteSpace(folder) Then File.WriteAllBytes(Path.Combine(folder, $"report-{kind}.png"), png)
            End Using
        Next
    End Sub

End Class
