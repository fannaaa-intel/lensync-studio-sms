Option Strict On
Option Explicit On
Option Infer On

Imports System.Threading.Tasks
Imports LenSync.App.Kit
Imports LenSync.Core.Common
Imports LenSync.Core.Models
Imports LenSync.Core.Services

Namespace Shell

    ''' <summary>
    ''' First-run setup (PLAN.md §6.1): 1 Studio profile → 2 Business hours → 3 Owner account → 4 Done.
    ''' Shown only while the database has no active Owner. Each step is validated by SetupService before
    ''' moving on; everything is saved in one transaction when step 3 is finished.
    ''' </summary>
    Public NotInheritable Class SetupWizardForm
        Inherits EntryForm

        Private ReadOnly _services As AppServices
        Private ReadOnly stpSteps As New LsSteps()
        Private _step As Integer

        ' Step 1
        Private ReadOnly lblStudioTitle As LsText = LsText.Heading("Tell us about the studio")
        Private ReadOnly lblStudioIntro As LsText = LsText.Para("This appears in the header, on the appointment slip and in every copied message. You can change it later in Settings.")
        Private ReadOnly txtStudioName As New LsInput With {.LabelText = "Studio name", .Required = True, .MaxLength = 120}
        Private ReadOnly txtAddress As New LsInput With {.LabelText = "Address", .MaxLength = 200}
        Private ReadOnly txtContact As New LsInput With {.LabelText = "Contact number", .MaxLength = 20, .Placeholder = "0917 555 0142"}
        Private ReadOnly txtEmail As New LsInput With {.LabelText = "Email", .MaxLength = 120}
        Private ReadOnly txtPrefix As New LsInput With {.LabelText = "Reference prefix", .Required = True, .MaxLength = 4}

        ' Step 2
        Private ReadOnly lblHoursTitle As LsText = LsText.Heading("When is the studio open?")
        Private ReadOnly lblHoursIntro As LsText = LsText.Para("Appointments can only be booked inside these hours. Holidays and one-off closed dates are added later in Settings.")
        Private ReadOnly _hourRows As New List(Of HoursRow)
        Private ReadOnly lblHoursError As New LsText With {.Font = Theme.Label, .ForeColor = Theme.Ink}

        ' Step 3
        Private ReadOnly lblOwnerTitle As LsText = LsText.Heading("Create the Owner account")
        Private ReadOnly lblOwnerIntro As LsText = LsText.Para("The Owner signs in with this account, adds staff accounts, and manages prices, hours and backups.")
        Private ReadOnly txtFullName As New LsInput With {.LabelText = "Full name", .Required = True, .MaxLength = 120}
        Private ReadOnly txtUsername As New LsInput With {.LabelText = "Username", .Required = True, .MaxLength = 40, .HintText = "Letters, numbers, dots or underscores"}
        Private ReadOnly txtPassword As New LsInput With {.LabelText = "Password", .Required = True, .IsPassword = True, .MaxLength = 72, .HintText = "At least 8 characters, with a letter and a number"}
        Private ReadOnly txtConfirm As New LsInput With {.LabelText = "Confirm password", .Required = True, .IsPassword = True, .MaxLength = 72}

        ' Step 4
        Private ReadOnly lblDoneTitle As LsText = LsText.Heading("All set")
        Private ReadOnly lblDoneIntro As LsText = LsText.Para(String.Empty)
        Private ReadOnly crdSummary As New LsCard With {.Viewfinder = True, .HasShadow = False}
        Private ReadOnly lblSummary As LsText = LsText.Para(String.Empty, Theme.Body, Theme.Charcoal)

        ' Footer
        Private ReadOnly pnlNav As New Panel()
        Private ReadOnly lblStepOf As New LsText With {.ForeColor = Theme.Slate, .TextAlign = ContentAlignment.MiddleLeft}
        Private ReadOnly btnBack As New LsButton With {.Text = "Back", .Kind = LsButtonKind.Ghost, .Glyph = Glyphs.Back}
        Private ReadOnly btnNext As New LsButton With {.Text = "Next", .Kind = LsButtonKind.Primary, .Glyph = Glyphs.Forward, .GlyphAfter = True}

        ''' <summary>The Owner, signed in, once setup finishes.</summary>
        Public Property OwnerSession As SessionUser

        Public Sub New(services As AppServices)
            _services = services
            Text = "LenSync · First-run setup"
            ColumnWidth96 = 540
            Brand.Caption = "First-run setup"
            Brand.Tagline = "Welcome to LenSync. Four short steps set up the studio and its Owner account. Nothing is shared outside this studio's database."
            stpSteps.SetSteps("Studio profile", "Business hours", "Owner account", "Done")
            stpSteps.Dock = DockStyle.Top
            Brand.Content.Controls.Add(stpSteps)

            txtPrefix.Text = "LS"
            txtPrefix.HintText = "Codes look like LS-" & Clock.Now.ToString("yyMM") & "-0042"
            AddHandler txtPrefix.ValueChanged, Sub(s, e)
                                                   Dim p = txtPrefix.Text.Trim().ToUpperInvariant()
                                                   txtPrefix.HintText = "Codes look like " & If(p.Length = 0, "LS", p) & "-" & Clock.Now.ToString("yyMM") & "-0042"
                                               End Sub
            txtPrefix.InnerBox.CharacterCasing = CharacterCasing.Upper

            For Each h In BusinessHour.Defaults()
                Dim row As New HoursRow(h)
                AddHandler row.Changed, Sub(s, e) lblHoursError.Text = String.Empty
                _hourRows.Add(row)
            Next

            crdSummary.Controls.Add(lblSummary)
            AddHandler crdSummary.Resize, Sub(s, e)
                                              Dim pad = Theme.Dpi(28)
                                              lblSummary.Bounds = New Rectangle(pad, pad, Math.Max(10, crdSummary.Width - pad * 2), lblSummary.Height)
                                          End Sub

            pnlNav.Height = Theme.Dpi(Theme.ButtonHeight)
            pnlNav.BackColor = Theme.White
            pnlNav.Controls.AddRange(New Control() {lblStepOf, btnBack, btnNext})
            AddHandler pnlNav.Resize, Sub(s, e) LayoutNav()
            AddHandler btnBack.Click, Sub(s, e) GoTo_(_step - 1)
            AddHandler btnNext.Click, AddressOf NextClicked
            AcceptButton = btnNext

            GoTo_(0)
        End Sub

        Private Sub LayoutNav()
            Dim h = pnlNav.Height
            btnNext.Width = btnNext.PreferredWidth()
            btnNext.Bounds = New Rectangle(pnlNav.Width - btnNext.Width, 0, btnNext.Width, h)
            btnBack.Width = btnBack.PreferredWidth() - Theme.Dpi(16)
            btnBack.Bounds = New Rectangle(btnNext.Left - btnBack.Width - Theme.Dpi(8), 0, btnBack.Width, h)
            lblStepOf.Bounds = New Rectangle(0, 0, Math.Max(0, btnBack.Left - Theme.Dpi(12)), h)
        End Sub

        Private Sub GoTo_(stepIndex As Integer)
            _step = Math.Max(0, Math.Min(3, stepIndex))
            stpSteps.Current = _step
            ResetColumn()
            Select Case _step
                Case 0
                    Place(lblStudioTitle, 6)
                    Place(lblStudioIntro, 22)
                    Place(txtStudioName, 2)
                    Place(txtAddress, 2)
                    PlaceRow(txtContact, txtEmail, 2)
                    Place(txtPrefix, 18)
                Case 1
                    Place(lblHoursTitle, 6)
                    Place(lblHoursIntro, 16)
                    For Each row In _hourRows
                        Place(row, 0)
                    Next
                    Space(8)
                    Place(lblHoursError, 14)
                Case 2
                    Place(lblOwnerTitle, 6)
                    Place(lblOwnerIntro, 22)
                    Place(txtFullName, 2)
                    Place(txtUsername, 2)
                    PlaceRow(txtPassword, txtConfirm, 18)
                Case Else
                    Place(lblDoneTitle, 6)
                    Place(lblDoneIntro, 22)
                    crdSummary.Height = lblSummary.Height + Theme.Dpi(56)
                    Place(crdSummary, 24)
            End Select
            Place(pnlNav, 0)
            lblStepOf.Text = $"Step {_step + 1} of 4"
            btnBack.Visible = _step > 0 AndAlso _step < 3
            btnNext.Text = If(_step = 2, "Finish setup", If(_step = 3, "Start using LenSync", "Next"))
            btnNext.Glyph = If(_step = 2, Glyphs.Check, Glyphs.Forward)
            FinishColumn()
            LayoutNav()
            Select Case _step
                Case 0 : ActiveControl = txtStudioName
                Case 2 : ActiveControl = txtFullName
                Case Else : ActiveControl = btnNext
            End Select
        End Sub

        Private Function CurrentProfile() As StudioProfile
            Return New StudioProfile With {
                .StudioName = txtStudioName.Text,
                .Address = txtAddress.Text,
                .ContactNo = txtContact.Text,
                .Email = txtEmail.Text,
                .RefPrefix = txtPrefix.Text.Trim().ToUpperInvariant()
            }
        End Function

        Private Function CurrentHours() As List(Of BusinessHour)
            Return _hourRows.Select(Function(r) r.Value()).ToList()
        End Function

        Private Async Sub NextClicked(sender As Object, e As EventArgs)
            If btnNext.IsBusy Then Return
            Select Case _step
                Case 0
                    Dim r = SetupService.ValidateProfile(CurrentProfile())
                    If Not r.Ok Then
                        ShowFieldError(r)
                        Return
                    End If
                    GoTo_(1)
                Case 1
                    Dim r = SetupService.ValidateHours(CurrentHours())
                    If Not r.Ok Then
                        lblHoursError.Text = r.Message
                        Dim day As Integer
                        If Integer.TryParse(r.Field, day) Then _hourRows.First(Function(x) x.Weekday = day).SetError(True)
                        Return
                    End If
                    GoTo_(2)
                Case 2
                    Dim r = SetupService.ValidateOwner(txtFullName.Text, txtUsername.Text, txtPassword.Text, txtConfirm.Text)
                    If Not r.Ok Then
                        ShowFieldError(r)
                        Return
                    End If
                    Await SaveAsync()
                Case Else
                    DialogResult = DialogResult.OK
                    Close()
            End Select
        End Sub

        Private Async Function SaveAsync() As Task
            Dim input As New SetupInput With {
                .Profile = CurrentProfile(),
                .Hours = CurrentHours(),
                .OwnerFullName = txtFullName.Text,
                .OwnerUsername = txtUsername.Text,
                .OwnerPassword = txtPassword.Text,
                .OwnerPasswordConfirm = txtConfirm.Text
            }
            btnNext.SetBusy(True, "Saving…")
            btnBack.Enabled = False
            Dim result As Result(Of SessionUser) = Nothing
            Dim failure As Exception = Nothing
            Try
                result = Await Task.Run(Function() _services.Setup.Complete(input))
            Catch ex As Exception
                failure = ex
            Finally
                If Not IsDisposed Then
                    btnNext.SetBusy(False)
                    btnBack.Enabled = True
                End If
            End Try
            If IsDisposed Then Return
            If failure IsNot Nothing Then
                AppLog.Error("First-run setup failed.", failure)
                LsDialog.Error(Me, "Setup wasn't saved.", "LenSync couldn't write to the database. Nothing was changed. Check the connection and try again.")
                Return
            End If
            If Not result.Ok Then
                ShowFieldError(result)
                If result.Field.Length = 0 Then LsDialog.Warning(Me, "Setup wasn't saved.", result.Message)
                Return
            End If

            OwnerSession = result.Value
            _services.Audit.Record(OwnerSession.UserId, AuditActions.LoginSuccess, "users", OwnerSession.UserId, "Signed in at the end of first-run setup.")
            txtPassword.Text = String.Empty
            txtConfirm.Text = String.Empty
            Dim openDays = input.Hours.Where(Function(h) Not h.IsClosed).Select(Function(h) h.DayName.Substring(0, 3))
            lblDoneTitle.Text = $"All set, {OwnerSession.FirstName}"
            lblDoneIntro.Text = "The studio is ready. You're signed in as the Owner. Add staff accounts and check the price list in Settings next."
            lblSummary.Width = ColumnWidth - Theme.Dpi(56)
            lblSummary.Text = $"Studio:  {input.Profile.StudioName.Trim()}" & vbCrLf &
                              $"Open:  {String.Join(", ", openDays)}" & vbCrLf &
                              $"Owner sign-in:  {Validators.NormalizeUsername(input.OwnerUsername)}" & vbCrLf &
                              $"Reference codes:  {input.Profile.RefPrefix}-{Clock.Now:yyMM}-0001 onwards"
            GoTo_(3)
        End Function

        Private Sub ShowFieldError(r As Result)
            Dim target As LsInput = Nothing
            Select Case r.Field
                Case "studioName" : target = txtStudioName
                Case "address" : target = txtAddress
                Case "contactNo" : target = txtContact
                Case "email" : target = txtEmail
                Case "refPrefix" : target = txtPrefix
                Case "fullName" : target = txtFullName
                Case "username" : target = txtUsername
                Case "password" : target = txtPassword
                Case "confirm" : target = txtConfirm
            End Select
            If target IsNot Nothing Then
                target.SetError(r.Message)
                target.Focus()
            End If
        End Sub

    End Class

End Namespace
