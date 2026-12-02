Option Strict On
Option Explicit On
Option Infer On

Imports System.Globalization
Imports LenSync.App.Kit
Imports LenSync.App.Shell
Imports LenSync.Core.Common
Imports LenSync.Core.Models
Imports LenSync.Core.Services

Namespace Drawers

    Public Enum AppointmentDrawerMode
        ''' <summary>Book a new appointment.</summary>
        Book
        ''' <summary>Change package, add-ons, people, photographer or notes. The time stays.</summary>
        Edit
        ''' <summary>Move to another day or time: a new linked appointment replaces this one.</summary>
        Reschedule
    End Enum

    ''' <summary>
    ''' Book, edit or reschedule an appointment (PLAN.md §6.4). Left: client, package, add-ons, people, photographer,
    ''' notes. Right: the embedded availability picker, "1 Pick a day → 2 Pick a time" (§6.5A). The day and time
    ''' can only come from the calendar, which offers only times that pass the same rule the save runs again.
    ''' </summary>
    Public NotInheritable Class AppointmentDrawer
        Inherits FormDrawer

        Private ReadOnly _en As CultureInfo = CultureInfo.GetCultureInfo("en-US")
        Private ReadOnly _svc As AppServices
        Private ReadOnly _user As SessionUser
        Private ReadOnly _mode As AppointmentDrawerMode
        Private ReadOnly _existing As AppointmentDetail
        Private _packages As New List(Of Package)
        Private _addons As New List(Of Addon)
        Private _start As DateTime?
        Private _paxTouched As Boolean
        Private _filling As Boolean
        Private _clientDrawer As ClientDrawer

        ' Left column
        Private ReadOnly capClient As LsText = Caption("Client")
        Private ReadOnly lkpClient As New LsLookup With {.LabelText = "Client", .Required = True, .Placeholder = "Type a name or mobile number", .MaxLength = 80}
        Private ReadOnly lblClientFixed As New LsText With {.Font = Theme.BodyBold, .ForeColor = Theme.Ink}
        Private ReadOnly lnkNewClient As New LsLink With {.Text = "Add a new client", .Glyph = Glyphs.Add}
        Private ReadOnly capSession As LsText = Caption("Session")
        Private ReadOnly cboPackage As New LsSelect With {.LabelText = "Package", .Placeholder = "Choose a package"}
        Private ReadOnly lblAddons As New LsText With {.Text = "Add-ons", .Font = Theme.Label, .ForeColor = Theme.Charcoal}
        Private ReadOnly qtyAddons As New LsQtyList With {.MaxQty = AppointmentService.MaxAddonQty, .EmptyText = "No add-ons are offered."}
        Private ReadOnly cboPax As New LsSelect With {.LabelText = "People"}
        Private ReadOnly cboPhotographer As New LsSelect With {.LabelText = "Photographer"}
        Private ReadOnly lblPaxHint As LsText = LsText.Para(String.Empty, Theme.Hint)
        Private ReadOnly capNotes As LsText = Caption("Notes")
        Private ReadOnly txtNotes As New LsInput With {.LabelText = "Notes (optional)", .Multiline = True, .MaxLength = AppointmentService.MaxNotes, .Placeholder = "Outfits, props, reminders"}

        ' Right column
        Private ReadOnly ntcError As New LsNotice()
        Private ReadOnly capDay As LsText = Caption("1  Pick a day")
        Private ReadOnly calDays As New AvailabilityMonthControl With {.Compact = True}
        Private ReadOnly capTime As LsText = Caption("2  Pick a time")
        Private ReadOnly chpTimes As New SlotChipBoard()
        Private ReadOnly capWhen As LsText = Caption("When")
        Private ReadOnly lblWhenNote As LsText = LsText.Para("The day and time stay the same when you edit. To move this appointment, use Reschedule instead.", Theme.Small)
        Private ReadOnly crdSummary As New BookingSummary()

        ''' <summary>Raised after a successful save with what was saved and a message for the toast.</summary>
        Public Event Saved(outcome As BookingOutcome, message As String)

        ''' <param name="existing">The appointment for Edit and Reschedule; Nothing to book.</param>
        ''' <param name="prefillStart">Book: a start chosen elsewhere (e.g. the Availability view).</param>
        ''' <param name="prefillAddons">Book: add-ons chosen elsewhere (the Availability view's extra time), so the length matches.</param>
        Public Sub New(svc As AppServices, user As SessionUser, mode As AppointmentDrawerMode, existing As AppointmentDetail,
                       Optional prefillStart As DateTime? = Nothing, Optional prefillPackageId As Integer? = Nothing,
                       Optional prefillAddons As IEnumerable(Of AddonChoice) = Nothing)
            MyBase.New(980)
            _svc = svc
            _user = user
            _mode = mode
            _existing = existing
            Select Case mode
                Case AppointmentDrawerMode.Book
                    Title = "New appointment"
                    Subtitle = "Choose the client and package, then pick a day and a time."
                    btnSave.Text = "Book this time"
                Case AppointmentDrawerMode.Edit
                    Title = "Edit " & existing.RefCode
                    Subtitle = $"{existing.ClientName} · {AppointmentService.Moment(existing.StartAt)}"
                    btnSave.Text = "Save changes"
                Case Else
                    Title = "Reschedule " & existing.RefCode
                    Subtitle = $"{existing.ClientName} · now {AppointmentService.Moment(existing.StartAt)}. Pick the new day and time."
                    btnSave.Text = "Move here"
                    btnSave.Glyph = Glyphs.Forward
            End Select
            FooterHint = If(mode = AppointmentDrawerMode.Edit, "Changes are checked against other bookings.", "Only free times are offered, so bookings can't overlap.")

            Body.Controls.AddRange(New Control() {capClient, lkpClient, lblClientFixed, lnkNewClient, capSession, cboPackage, lblAddons, qtyAddons,
                                                  cboPax, cboPhotographer, lblPaxHint, capNotes, txtNotes,
                                                  ntcError, capDay, calDays, capTime, chpTimes, capWhen, lblWhenNote, crdSummary})
            Dim booking = mode = AppointmentDrawerMode.Book
            lkpClient.Visible = booking
            lnkNewClient.Visible = booking
            lblClientFixed.Visible = Not booking
            Dim picking = mode <> AppointmentDrawerMode.Edit
            capDay.Visible = picking : calDays.Visible = picking : capTime.Visible = picking : chpTimes.Visible = picking
            capWhen.Visible = Not picking : lblWhenNote.Visible = Not picking

            LoadLists(prefillPackageId)
            If existing Is Nothing AndAlso prefillAddons IsNot Nothing Then
                _filling = True
                For Each a In prefillAddons
                    qtyAddons.SetQty(a.AddonId, a.Qty)
                Next
                _filling = False
            End If
            If existing IsNot Nothing Then
                lblClientFixed.Text = $"{existing.ClientName} · {Validators.FormatMobile(existing.MobileNo)}"
                txtNotes.Text = existing.Notes
            End If
            If mode = AppointmentDrawerMode.Edit Then _start = existing.StartAt

            ' Where the calendar opens.
            Dim today = Clock.Today
            Dim firstDay As DateTime? = Nothing
            If prefillStart.HasValue AndAlso prefillStart.Value.Date >= today Then
                firstDay = prefillStart.Value.Date
                _start = prefillStart
            ElseIf mode = AppointmentDrawerMode.Reschedule AndAlso existing.StartAt.Date >= today Then
                firstDay = existing.StartAt.Date
            End If
            Dim month = If(firstDay, today)
            calDays.ShowLoading(month)
            calDays.SelectedDate = firstDay

            AddHandler lkpClient.SearchRequested, AddressOf SearchClients
            AddHandler lkpClient.SelectionChanged, Sub(s, e) If lkpClient.SelectedItem IsNot Nothing Then lkpClient.ClearError()
            AddHandler lnkNewClient.Click, Sub(s, e) OpenClientDrawer()
            AddHandler cboPackage.SelectionChanged, Sub(s, e) PackageChanged()
            AddHandler qtyAddons.QuantityChanged, Sub(s, e) LengthChanged()
            AddHandler cboPax.SelectionChanged, Sub(s, e)
                                                    If Not _filling Then _paxTouched = True
                                                    UpdatePaxHint()
                                                End Sub
            AddHandler calDays.DayPicked, Sub(s, e) DayPicked()
            AddHandler calDays.MonthRequested, Sub(m) LoadMonth(m)
            AddHandler calDays.NextAvailableRequested, Sub(s, e) GoToNextFree()
            AddHandler chpTimes.TimePicked, Sub(s, e) TimePicked()
            AddHandler chpTimes.JumpRequested, Sub(d) GoToDay(d)
            AddHandler chpTimes.SizeChanged, Sub(s, e) LayoutColumns()
            AddHandler ntcError.SizeChanged, Sub(s, e) LayoutColumns()
            AddHandler lblPaxHint.SizeChanged, Sub(s, e) LayoutColumns()
            AddHandler Body.Resize, Sub(s, e) LayoutColumns()
            UpdatePaxHint()
            LayoutColumns()
        End Sub

        Private Shared Function Caption(text As String) As LsText
            Return New LsText With {.Text = text.ToUpperInvariant(), .Font = Theme.Caption, .ForeColor = Theme.Slate}
        End Function

        ''' <summary>Opens the drawer over <paramref name="host"/>, as wide as fits (up to 980 px at 96 dpi).</summary>
        Public Sub OpenOver(host As Control)
            Width = Math.Max(Theme.Dpi(720), Math.Min(Theme.Dpi(980), host.ClientSize.Width - Theme.Dpi(16)))
            OpenIn(host)
            LayoutColumns()
            RefreshAvailability()
            If _mode = AppointmentDrawerMode.Book Then lkpClient.Focus() Else cboPackage.Focus()
        End Sub

        ' ---------------------------------------------------------------- data
        Private Sub LoadLists(prefillPackageId As Integer?)
            _filling = True
            Try
                Dim photographers As List(Of Photographer) = Nothing
                Try
                    _packages = _svc.Appointments.ListPackages()
                    _addons = _svc.Catalog.ListAddons(True)
                    photographers = _svc.Appointments.ListPhotographers()
                Catch ex As Exception
                    AppLog.Error("The booking form's lists couldn't load.", ex)
                    ShowProblem("The package list couldn't load.", "Check that MySQL is running in XAMPP, then close and reopen this form.")
                    photographers = New List(Of Photographer)
                End Try
                ' An edit keeps a package that is no longer offered.
                If _existing IsNot Nothing AndAlso Not _packages.Any(Function(p) p.PackageId = _existing.PackageId) Then
                    Dim old = _svc.Catalog.ListPackages(True).FirstOrDefault(Function(p) p.PackageId = _existing.PackageId)
                    If old IsNot Nothing Then _packages.Add(old)
                End If
                For Each p In _packages
                    Dim label = $"{p.Name} · {p.DurationMin} min · {Validators.FormatMoney(p.BasePrice)}" & If(p.IsActive, "", " (no longer offered)")
                    cboPackage.Items.Add(New LsSelectItem(label, p.PackageId))
                Next

                Dim keep = If(_existing Is Nothing, New List(Of Integer), _existing.Lines.Select(Function(l) l.AddonId).ToList())
                Dim shown = _addons.Where(Function(a) a.IsActive OrElse keep.Contains(a.AddonId)).ToList()
                qtyAddons.SetRows(shown.Select(Function(a) New LsQtyRow With {
                    .Key = a.AddonId, .Title = a.Name,
                    .Detail = $"{Validators.FormatMoney(a.Price)} per {a.UnitLabel}" & If(a.ExtraMin > 0, $" · adds {a.ExtraMin} min", "") & If(a.IsActive, "", " · no longer offered")}))

                For n = 1 To CatalogService.MaxPax
                    cboPax.Items.Add(New LsSelectItem(If(n = 1, "1 person", $"{n} people"), n))
                Next
                cboPhotographer.Items.Add(New LsSelectItem("Not assigned", Nothing))
                Dim phs = photographers.ToList()
                If _existing IsNot Nothing AndAlso _existing.PhotographerId.HasValue AndAlso Not phs.Any(Function(p) p.PhotographerId = _existing.PhotographerId.Value) Then
                    phs.Add(New Photographer With {.PhotographerId = _existing.PhotographerId.Value, .FullName = If(_existing.PhotographerName, "Photographer"), .IsActive = False})
                End If
                For Each ph In phs
                    cboPhotographer.Items.Add(New LsSelectItem(ph.FullName & If(ph.IsActive, "", " (inactive)"), ph.PhotographerId))
                Next

                If _existing IsNot Nothing Then
                    cboPackage.SelectValue(_existing.PackageId)
                    For Each l In _existing.Lines
                        qtyAddons.SetQty(l.AddonId, l.Qty)
                    Next
                    cboPax.SelectValue(_existing.PaxCount)
                    _paxTouched = True
                    If _existing.PhotographerId.HasValue Then cboPhotographer.SelectValue(_existing.PhotographerId.Value) Else cboPhotographer.SelectedIndex = 0
                Else
                    If prefillPackageId.HasValue Then cboPackage.SelectValue(prefillPackageId.Value)
                    cboPhotographer.SelectedIndex = 0
                    Dim p = SelectedPackage()
                    cboPax.SelectValue(If(p Is Nothing, 1, p.PaxIncluded))
                End If
            Finally
                _filling = False
            End Try
        End Sub

        Private Function SelectedPackage() As Package
            Dim id = cboPackage.SelectedValue
            If id Is Nothing Then Return Nothing
            Return _packages.FirstOrDefault(Function(p) p.PackageId = CInt(id))
        End Function

        Private Function Choices() As List(Of AddonChoice)
            Return qtyAddons.Rows.Where(Function(r) r.Qty > 0).Select(Function(r) New AddonChoice With {.AddonId = r.Key, .Qty = r.Qty}).ToList()
        End Function

        Private Function CurrentQuote() As Quote
            Dim p = SelectedPackage()
            If p Is Nothing Then Return Nothing
            Return AppointmentService.ComputeQuote(p, _addons, Choices())
        End Function

        Private ReadOnly Property ExcludeId As Integer?
            Get
                Return If(_existing Is Nothing, CType(Nothing, Integer?), _existing.AppointmentId)
            End Get
        End Property

        ' ---------------------------------------------------------------- reactions
        Private Sub SearchClients(text As String)
            Dim q = If(text, String.Empty).Trim()
            If q.Length < 2 Then
                lkpClient.SetResults(New List(Of LsSelectItem))
                Return
            End If
            Try
                Dim found = _svc.Clients.Search(q, False).Take(8).
                    Select(Function(c) New LsSelectItem($"{c.FullName} · {Validators.FormatMobile(c.MobileNo)}", c.ClientId)).ToList()
                lkpClient.SetResults(found, $"No client matches ""{q}"". Use Add a new client below.")
            Catch ex As Exception
                AppLog.Error("Client search failed.", ex)
            End Try
        End Sub

        Private Sub OpenClientDrawer()
            If Parent Is Nothing Then Return
            _clientDrawer = New ClientDrawer(_svc, _user, Nothing)
            AddHandler _clientDrawer.Saved, Sub(id)
                                                Try
                                                    Dim c = _svc.Clients.GetClient(id)
                                                    If c IsNot Nothing Then lkpClient.SetSelected(New LsSelectItem($"{c.FullName} · {Validators.FormatMobile(c.MobileNo)}", c.ClientId))
                                                Catch ex As Exception
                                                    AppLog.Error("The new client couldn't be read back.", ex)
                                                End Try
                                            End Sub
            AddHandler _clientDrawer.OpenClientRequested, Sub(id)
                                                              _clientDrawer.CloseDrawer()
                                                              Dim c = _svc.Clients.GetClient(id)
                                                              If c IsNot Nothing AndAlso Not c.IsArchived Then
                                                                  lkpClient.SetSelected(New LsSelectItem($"{c.FullName} · {Validators.FormatMobile(c.MobileNo)}", c.ClientId))
                                                              End If
                                                          End Sub
            _clientDrawer.OpenIn(Parent)
            _clientDrawer.FocusFirst()
        End Sub

        Private Sub PackageChanged()
            If _filling Then Return
            Dim p = SelectedPackage()
            If p IsNot Nothing AndAlso Not _paxTouched Then
                _filling = True
                cboPax.SelectValue(p.PaxIncluded)
                _filling = False
            End If
            UpdatePaxHint()
            LengthChanged()
        End Sub

        Private Sub UpdatePaxHint()
            Dim p = SelectedPackage()
            Dim pax = If(cboPax.SelectedValue Is Nothing, 1, CInt(cboPax.SelectedValue))
            Dim included = If(p Is Nothing, 0, If(p.PaxMax, p.PaxIncluded))
            Dim text = String.Empty
            If p IsNot Nothing AndAlso pax > included Then
                Dim extra = pax - included
                text = $"{p.Name} covers {If(included = 1, "1 person", $"up to {included} people")}. Add ""Additional pax"" for the {If(extra = 1, "extra person", $"{extra} extra people")} if the studio charges for it."
            End If
            lblPaxHint.Text = text
            lblPaxHint.Visible = text.Length > 0
        End Sub

        Private Sub LengthChanged()
            If _filling Then Return
            ntcError.HideMessage()
            If _mode = AppointmentDrawerMode.Edit Then
                UpdateSummary()
            Else
                RefreshAvailability()
            End If
        End Sub

        Private Sub RefreshAvailability()
            If _mode = AppointmentDrawerMode.Edit Then
                UpdateSummary()
                Return
            End If
            LoadMonth(calDays.Month)
        End Sub

        Private Sub LoadMonth(month As DateTime)
            Dim q = CurrentQuote()
            If q Is Nothing Then
                calDays.ShowLoading(month)
                chpTimes.ShowHint("Choose a package first. Its length decides which times fit.")
                UpdateSummary()
                Return
            End If
            calDays.ShowLoading(month)
            Dim m As MonthAvailability = Nothing
            Try
                Cursor.Current = Cursors.WaitCursor
                m = _svc.Availability.GetMonth(month, q.DurationMin, ExcludeId)
            Catch ex As Exception
                AppLog.Error("Availability couldn't load.", ex)
                ShowProblem("Free times couldn't load.", "Check that MySQL is running in XAMPP, then change the month to try again.")
                Return
            Finally
                Cursor.Current = Cursors.Default
            End Try
            calDays.SetData(m)
            ShowSelectedDay()
        End Sub

        Private Sub ShowSelectedDay()
            Dim q = CurrentQuote()
            Dim day = calDays.SelectedDay
            If q Is Nothing Then
                chpTimes.ShowHint("Choose a package first. Its length decides which times fit.")
            ElseIf day Is Nothing Then
                chpTimes.ShowHint(If(calDays.SelectedDate.HasValue, "Loading…", "Pick a day on the calendar. Each day says how many times are left."))
            Else
                Dim nextFree As DateTime? = Nothing
                If day.FreeCount = 0 AndAlso day.State <> DayState.Past Then
                    Try
                        Dim n = _svc.Availability.NextAvailableDay(day.Date.AddDays(1), q.DurationMin, ExcludeId)
                        If n IsNot Nothing Then nextFree = n.Date
                    Catch ex As Exception
                        AppLog.Error("Next free day lookup failed.", ex)
                    End Try
                End If
                chpTimes.ShowDay(day, q.PackageName, nextFree)
                chpTimes.SelectStart(_start)
                If _start.HasValue AndAlso chpTimes.SelectedChip Is Nothing AndAlso _mode <> AppointmentDrawerMode.Edit Then _start = Nothing
            End If
            UpdateSummary()
        End Sub

        Private Sub DayPicked()
            ntcError.HideMessage()
            If _start.HasValue AndAlso calDays.SelectedDate.HasValue AndAlso _start.Value.Date <> calDays.SelectedDate.Value Then _start = Nothing
            ShowSelectedDay()
            ScrollToTimes()
        End Sub

        ''' <summary>On short screens (1280 × 720) step 2 starts below the fold: bring it up once a day is picked.</summary>
        Private Sub ScrollToTimes()
            If chpTimes.Top + Theme.Dpi(96) <= Body.ClientSize.Height Then Return
            Dim absTop = capTime.Top - Body.AutoScrollPosition.Y
            Body.AutoScrollPosition = New Point(0, Math.Max(0, absTop - Theme.Dpi(8)))
        End Sub

        Private Sub TimePicked()
            ntcError.HideMessage()
            Dim c = chpTimes.SelectedChip
            _start = If(c Is Nothing, CType(Nothing, DateTime?), c.StartAt)
            UpdateSummary()
        End Sub

        Private Sub GoToDay(d As DateTime)
            calDays.SelectedDate = d
            _start = Nothing
            If d.Month <> calDays.Month.Month OrElse d.Year <> calDays.Month.Year Then
                LoadMonth(d)
            Else
                ShowSelectedDay()
            End If
            ScrollToTimes()
        End Sub

        Private Sub GoToNextFree()
            Dim q = CurrentQuote()
            If q Is Nothing Then
                chpTimes.ShowHint("Choose a package first. Its length decides which times fit.")
                Return
            End If
            Dim from = If(calDays.SelectedDate.HasValue, calDays.SelectedDate.Value.AddDays(1), Clock.Today)
            Try
                Dim n = _svc.Availability.NextAvailableDay(from, q.DurationMin, ExcludeId)
                If n Is Nothing Then
                    ShowProblem($"No free time for {q.DurationMin} minutes in the next six months.", "Check the business hours and closed dates in Settings.")
                    Return
                End If
                GoToDay(n.Date)
            Catch ex As Exception
                AppLog.Error("Next free day lookup failed.", ex)
                ShowProblem("The next free day couldn't be found.", "Check that MySQL is running in XAMPP.")
            End Try
        End Sub

        Private Sub UpdateSummary()
            Dim q = CurrentQuote()
            Dim whenText As String
            If _start.HasValue AndAlso q IsNot Nothing Then
                Dim e = _start.Value.AddMinutes(q.DurationMin)
                whenText = $"{_start.Value.ToString("ddd, MMM d", _en)} · {_start.Value.ToString("h:mm", _en)} – {e.ToString("h:mm tt", _en)}"
            ElseIf _mode = AppointmentDrawerMode.Edit Then
                whenText = AppointmentService.Moment(_existing.StartAt)
            Else
                whenText = "No time picked yet"
            End If
            Dim detail = "Choose a package to see the length and quoted amount."
            If q IsNot Nothing Then
                Dim extras = q.Lines.Sum(Function(l) l.Qty)
                detail = $"{q.PackageName}{If(extras > 0, $" + {extras} add-on{If(extras = 1, "", "s")}", "")} · {q.DurationMin} min · {Validators.FormatMoney(q.Total)} quoted (not collected)"
            End If
            crdSummary.SetText(whenText, detail, _start.HasValue)
            btnSave.Enabled = q IsNot Nothing AndAlso (_start.HasValue OrElse _mode = AppointmentDrawerMode.Edit)
        End Sub

        Private Sub ShowProblem(title As String, detail As String)
            ntcError.ShowMessage(LsNoticeKind.Error, title, detail)
            LayoutColumns()
            Body.ScrollControlIntoView(ntcError)
        End Sub

        ' ---------------------------------------------------------------- layout
        Private Sub LayoutColumns()
            If Body.ClientSize.Width <= 0 Then Return
            Dim pad = Theme.Dpi(24)
            Dim gapCols = Theme.Dpi(32)
            Dim usable = Body.ClientSize.Width - pad * 2 - Theme.Dpi(4)
            Dim leftW = Math.Max(Theme.Dpi(300), Math.Min(Theme.Dpi(380), CInt(usable * 0.42)))
            Dim rightW = Math.Max(Theme.Dpi(300), usable - leftW - gapCols)
            Dim xL = pad, xR = pad + leftW + gapCols
            Dim oy = Body.AutoScrollPosition.Y
            Dim gap = Theme.Dpi(2)

            ' Left column
            Dim y = Theme.Dpi(4)
            Place(capClient, xL, y, leftW, Theme.Dpi(22), oy) : y += Theme.Dpi(26)
            If _mode = AppointmentDrawerMode.Book Then
                Place(lkpClient, xL, y, leftW, lkpClient.PreferredFieldHeight(), oy) : y += lkpClient.Height - Theme.Dpi(4)
                Place(lnkNewClient, xL, y, lnkNewClient.Width, lnkNewClient.Height, oy) : y += lnkNewClient.Height + Theme.Dpi(14)
            Else
                Place(lblClientFixed, xL, y, leftW, Theme.Dpi(26), oy) : y += Theme.Dpi(26) + Theme.Dpi(14)
            End If
            Place(capSession, xL, y, leftW, Theme.Dpi(22), oy) : y += Theme.Dpi(26)
            Place(cboPackage, xL, y, leftW, cboPackage.PreferredFieldHeight(), oy) : y += cboPackage.Height + Theme.Dpi(14)
            Place(lblAddons, xL, y, leftW, Theme.Dpi(20), oy) : y += Theme.Dpi(22)
            Place(qtyAddons, xL, y, leftW, qtyAddons.PreferredHeight(), oy) : y += qtyAddons.Height + Theme.Dpi(14)
            Dim half = (leftW - Theme.Dpi(12)) \ 2
            Place(cboPax, xL, y, half, cboPax.PreferredFieldHeight(), oy)
            Place(cboPhotographer, xL + half + Theme.Dpi(12), y, leftW - half - Theme.Dpi(12), cboPhotographer.PreferredFieldHeight(), oy)
            y += cboPax.Height + Theme.Dpi(6)
            If lblPaxHint.Text.Length > 0 Then
                Place(lblPaxHint, xL, y, leftW, lblPaxHint.NeededHeight(), oy) : y += lblPaxHint.Height + Theme.Dpi(8)
            End If
            y += Theme.Dpi(8)
            Place(capNotes, xL, y, leftW, Theme.Dpi(22), oy) : y += Theme.Dpi(26)
            Place(txtNotes, xL, y, leftW, txtNotes.PreferredFieldHeight(), oy) : y += txtNotes.Height + gap
            Dim leftBottom = y

            ' Right column
            y = Theme.Dpi(4)
            If ntcError.Visible Then
                ntcError.Width = rightW
                Place(ntcError, xR, y, rightW, ntcError.Height, oy) : y += ntcError.Height + Theme.Dpi(12)
            End If
            If _mode = AppointmentDrawerMode.Edit Then
                Place(capWhen, xR, y, rightW, Theme.Dpi(22), oy) : y += Theme.Dpi(28)
                Place(crdSummary, xR, y, rightW, Theme.Dpi(84), oy) : y += crdSummary.Height + Theme.Dpi(12)
                Place(lblWhenNote, xR, y, rightW, lblWhenNote.NeededHeight(), oy) : y += lblWhenNote.Height
            Else
                Place(capDay, xR, y, rightW, Theme.Dpi(22), oy) : y += Theme.Dpi(24)
                calDays.Width = rightW
                Place(calDays, xR, y, rightW, calDays.PreferredHeight(), oy) : y += calDays.Height + Theme.Dpi(16)
                Place(capTime, xR, y, rightW, Theme.Dpi(22), oy) : y += Theme.Dpi(28)
                If chpTimes.Width <> rightW Then chpTimes.Width = rightW
                Place(chpTimes, xR, y, rightW, chpTimes.Height, oy) : y += chpTimes.Height + Theme.Dpi(8)
                Place(crdSummary, xR, y, rightW, Theme.Dpi(84), oy) : y += crdSummary.Height
            End If
            Dim bottom = Math.Max(leftBottom, y) + Theme.Dpi(24)
            Body.AutoScrollMinSize = New Size(0, bottom)
        End Sub

        Private Shared Sub Place(c As Control, x As Integer, y As Integer, w As Integer, h As Integer, scrollY As Integer)
            Dim b As New Rectangle(x, y + scrollY, w, h)
            If c.Bounds <> b Then c.Bounds = b
        End Sub

        ' ---------------------------------------------------------------- save
        Protected Overrides Sub SaveClicked()
            If btnSave.IsBusy OrElse Not btnSave.Enabled Then Return
            ntcError.HideMessage()
            Dim input As New AppointmentInput With {
                .AppointmentId = If(_mode = AppointmentDrawerMode.Edit, ExcludeId, CType(Nothing, Integer?)),
                .ClientId = If(_existing IsNot Nothing, _existing.ClientId, If(lkpClient.SelectedValue Is Nothing, 0, CInt(lkpClient.SelectedValue))),
                .PackageId = If(cboPackage.SelectedValue Is Nothing, 0, CInt(cboPackage.SelectedValue)),
                .PaxCount = If(cboPax.SelectedValue Is Nothing, 1, CInt(cboPax.SelectedValue)),
                .PhotographerId = If(cboPhotographer.SelectedValue Is Nothing, CType(Nothing, Integer?), CInt(cboPhotographer.SelectedValue)),
                .StartAt = _start,
                .Notes = txtNotes.Text}
            input.Addons.AddRange(Choices())
            Try
                btnSave.SetBusy(True, "Saving…")
                Dim r As Result(Of BookingOutcome)
                Select Case _mode
                    Case AppointmentDrawerMode.Book : r = _svc.Appointments.Create(_user, input)
                    Case AppointmentDrawerMode.Edit : r = _svc.Appointments.Update(_user, input)
                    Case Else : r = _svc.Appointments.Reschedule(_user, _existing.AppointmentId, input)
                End Select
                btnSave.SetBusy(False)
                If Not r.Ok Then
                    Select Case r.Field
                        Case "client"
                            If _mode = AppointmentDrawerMode.Book Then ShowError(r.Message, lkpClient) Else ShowProblem("Not saved", r.Message)
                        Case "notes" : ShowError(r.Message, txtNotes)
                        Case "time"
                            ShowProblem("That time can't be booked.", r.Message & " The calendar now shows what's free.")
                            _start = Nothing
                            RefreshAvailability()
                        Case Else : ShowProblem("Not saved", r.Message)
                    End Select
                    Return
                End If
                RaiseEvent Saved(r.Value, r.Message)
                CloseDrawer()
            Catch ex As Exception
                btnSave.SetBusy(False)
                AppLog.Error("Saving an appointment failed.", ex)
                LsDialog.Error(FindForm(), "The appointment wasn't saved.", "LenSync couldn't reach the database. Nothing was changed.")
            End Try
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing AndAlso _clientDrawer IsNot Nothing Then _clientDrawer.Dispose()
            MyBase.Dispose(disposing)
        End Sub

        ''' <summary>The "what you're booking" card under the time list. Viewfinder brackets once a time is picked.</summary>
        Private NotInheritable Class BookingSummary
            Inherits Control

            Private _when As String = String.Empty
            Private _detail As String = String.Empty
            Private _picked As Boolean

            Public Sub New()
                SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or ControlStyles.UserPaint, True)
                BackColor = Theme.White
                Height = Theme.Dpi(84)
            End Sub

            Public Sub SetText(whenText As String, detail As String, picked As Boolean)
                _when = whenText
                _detail = detail
                _picked = picked
                Invalidate()
            End Sub

            Protected Overrides Sub OnPaint(e As PaintEventArgs)
                Dim g = e.Graphics
                Gfx.HighQuality(g)
                g.Clear(BackColor)
                Dim r As New RectangleF(Theme.DpiF(4), Theme.DpiF(4), Width - Theme.DpiF(8), Height - Theme.DpiF(8))
                Gfx.FillRounded(g, Theme.Snow, r, Theme.DpiF(Theme.RadiusSmall))
                If _picked Then Gfx.Viewfinder(g, New RectangleF(0, 0, Width, Height), Theme.Ink, Theme.DpiF(12), Theme.DpiF(1.75F))
                Dim x = Theme.Dpi(20)
                Gfx.Glyph(g, Glyphs.Clock, 13.0F, If(_picked, Theme.Ink, Theme.Silver), New Rectangle(x, Theme.Dpi(14), Theme.Dpi(24), Theme.Dpi(30)))
                Dim tx = x + Theme.Dpi(36), tw = Width - tx - Theme.Dpi(16)
                Gfx.Text(g, _when, Theme.TitleSmall, If(_picked, Theme.Ink, Theme.Slate), New Rectangle(tx, Theme.Dpi(14), tw, Theme.Dpi(30)))
                Gfx.Text(g, _detail, Theme.Small, Theme.Charcoal, New Rectangle(tx, Theme.Dpi(46), tw, Theme.Dpi(22)))
            End Sub

        End Class

    End Class

End Namespace
