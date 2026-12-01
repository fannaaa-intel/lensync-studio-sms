Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.App.Kit
Imports LenSync.App.Shell
Imports LenSync.Core.Common
Imports LenSync.Core.Models
Imports LenSync.Core.Services

Namespace Drawers

    ''' <summary>Add or edit a package (PLAN.md §6.3). Owner only; the service checks the role again.</summary>
    Public NotInheritable Class PackageDrawer
        Inherits FormDrawer

        Private ReadOnly _svc As AppServices
        Private ReadOnly _user As SessionUser
        Private ReadOnly _id As Integer
        Private ReadOnly txtName As New LsInput With {.LabelText = "Package name", .Required = True, .MaxLength = 80}
        Private ReadOnly cboCategory As New LsSelect With {.LabelText = "Category"}
        Private ReadOnly txtPrice As New LsInput With {.LabelText = "Base price (₱)", .Required = True, .MaxLength = 12, .Placeholder = "800.00"}
        Private ReadOnly txtDuration As New LsInput With {.LabelText = "Session length (min)", .Required = True, .MaxLength = 3, .HintText = "5-minute steps. Drives availability."}
        Private ReadOnly txtPax As New LsInput With {.LabelText = "Pax included", .Required = True, .MaxLength = 2}
        Private ReadOnly txtPaxMax As New LsInput With {.LabelText = "Up to (optional)", .MaxLength = 2, .HintText = "With the Additional pax add-on"}
        Private ReadOnly txtBackdrops As New LsInput With {.LabelText = "Backdrops included", .MaxLength = 2}
        Private ReadOnly txtPrints As New LsInput With {.LabelText = "Prints included", .MaxLength = 2}
        Private ReadOnly txtDescription As New LsInput With {.LabelText = "Description (optional)", .MaxLength = 1000, .Multiline = True, .BoxHeight96 = 84}
        Private ReadOnly chkActive As New LsCheck With {.Text = "Active (can be booked)", .Checked = True}

        Public Event Saved(packageId As Integer)

        Public Sub New(svc As AppServices, user As SessionUser, existing As Package)
            MyBase.New(480)
            _svc = svc
            _user = user
            _id = If(existing Is Nothing, 0, existing.PackageId)
            Title = If(existing Is Nothing, "Add a package", "Edit package")
            Subtitle = If(existing Is Nothing, "New package", existing.Name)
            FooterHint = "Past bookings keep the price they were booked at."
            btnSave.Text = If(existing Is Nothing, "Add package", "Save changes")

            For Each c In PackageCategories.All
                cboCategory.Items.Add(New LsSelectItem(c, c))
            Next
            cboCategory.Height = txtPrice.Height
            Dim p = If(existing, New Package With {.Category = "Solo", .DurationMin = 15, .PaxIncluded = 1, .BackdropsIncluded = 1})
            If existing IsNot Nothing Then txtName.Text = p.Name
            cboCategory.SelectValue(p.Category)
            txtPrice.Text = If(existing Is Nothing, "", p.BasePrice.ToString("0.00", Globalization.CultureInfo.InvariantCulture))
            txtDuration.Text = p.DurationMin.ToString()
            txtPax.Text = p.PaxIncluded.ToString()
            txtPaxMax.Text = If(p.PaxMax.HasValue, p.PaxMax.Value.ToString(), "")
            txtBackdrops.Text = p.BackdropsIncluded.ToString()
            txtPrints.Text = p.PrintsIncluded.ToString()
            txtDescription.Text = p.Description
            chkActive.Checked = p.IsActive

            Section("Package")
            Stack(txtName)
            StackRow(cboCategory, txtPrice)
            Section("What's included")
            StackRow(txtDuration, txtPax)
            StackRow(txtPaxMax, txtBackdrops)
            StackRow(txtPrints, New Panel With {.Height = 1, .BackColor = Theme.White})
            Stack(txtDescription)
            Stack(chkActive, 12)
        End Sub

        Public Sub FocusFirst()
            txtName.Focus()
        End Sub

        Private Function ReadWhole(box As LsInput, ByRef value As Integer, Optional optionalBlank As Boolean = False) As Boolean
            If optionalBlank AndAlso box.Text.Trim().Length = 0 Then Return True
            If Validators.TryParseWhole(box.Text, value) Then Return True
            box.SetError("Enter a whole number.")
            box.Focus()
            Return False
        End Function

        Protected Overrides Sub SaveClicked()
            Dim price As Decimal
            If Not Validators.TryParseMoney(txtPrice.Text, price) Then
                ShowError("Enter an amount like 800 or 1,250.50.", txtPrice)
                Return
            End If
            Dim duration, pax, paxMax, backdrops, prints As Integer
            If Not ReadWhole(txtDuration, duration) Then Return
            If Not ReadWhole(txtPax, pax) Then Return
            If Not ReadWhole(txtPaxMax, paxMax, optionalBlank:=True) Then Return
            If Not ReadWhole(txtBackdrops, backdrops) Then Return
            If Not ReadWhole(txtPrints, prints) Then Return
            Dim p As New Package With {
                .PackageId = _id, .Name = txtName.Text, .Category = CStr(cboCategory.SelectedValue), .BasePrice = price,
                .DurationMin = duration, .PaxIncluded = pax,
                .PaxMax = If(txtPaxMax.Text.Trim().Length = 0, CType(Nothing, Integer?), paxMax),
                .BackdropsIncluded = backdrops, .PrintsIncluded = prints, .Description = txtDescription.Text, .IsActive = chkActive.Checked}
            Try
                Dim r = _svc.Catalog.SavePackage(_user, p)
                If Not r.Ok Then
                    Dim target As LsInput = Nothing
                    Select Case r.Field
                        Case "name" : target = txtName
                        Case "price" : target = txtPrice
                        Case "duration" : target = txtDuration
                        Case "pax" : target = txtPax
                        Case "paxMax" : target = txtPaxMax
                        Case "backdrops" : target = txtBackdrops
                        Case "prints" : target = txtPrints
                        Case "description" : target = txtDescription
                    End Select
                    ShowError(r.Message, target)
                    Return
                End If
                RaiseEvent Saved(r.Value)
                CloseDrawer()
            Catch ex As Exception
                AppLog.Error("Saving a package failed.", ex)
                LsDialog.Error(FindForm(), "The package wasn't saved.", "LenSync couldn't reach the database. Nothing was changed.")
            End Try
        End Sub

    End Class

    ''' <summary>Add or edit an add-on. Extra minutes lengthen the session it's added to.</summary>
    Public NotInheritable Class AddonDrawer
        Inherits FormDrawer

        Private ReadOnly _svc As AppServices
        Private ReadOnly _user As SessionUser
        Private ReadOnly _id As Integer
        Private ReadOnly txtName As New LsInput With {.LabelText = "Add-on name", .Required = True, .MaxLength = 80}
        Private ReadOnly txtUnit As New LsInput With {.LabelText = "Unit", .Required = True, .MaxLength = 20, .HintText = "each, person, print, pack…"}
        Private ReadOnly txtPrice As New LsInput With {.LabelText = "Price per unit (₱)", .Required = True, .MaxLength = 12}
        Private ReadOnly txtExtra As New LsInput With {.LabelText = "Extra minutes per unit", .MaxLength = 3, .HintText = "0 if it adds no time"}
        Private ReadOnly chkActive As New LsCheck With {.Text = "Active (can be added to bookings)", .Checked = True}

        Public Event Saved(addonId As Integer)

        Public Sub New(svc As AppServices, user As SessionUser, existing As Addon)
            MyBase.New(440)
            _svc = svc
            _user = user
            _id = If(existing Is Nothing, 0, existing.AddonId)
            Title = If(existing Is Nothing, "Add an add-on", "Edit add-on")
            Subtitle = If(existing Is Nothing, "New add-on", existing.Name)
            FooterHint = "Add-ons are deactivated, never deleted."
            btnSave.Text = If(existing Is Nothing, "Add add-on", "Save changes")
            Dim a = If(existing, New Addon With {.UnitLabel = "each"})
            If existing IsNot Nothing Then
                txtName.Text = a.Name
                txtPrice.Text = a.Price.ToString("0.00", Globalization.CultureInfo.InvariantCulture)
            End If
            txtUnit.Text = a.UnitLabel
            txtExtra.Text = a.ExtraMin.ToString()
            chkActive.Checked = a.IsActive
            Section("Add-on")
            Stack(txtName)
            StackRow(txtUnit, txtPrice)
            Stack(txtExtra)
            Stack(chkActive, 12)
        End Sub

        Public Sub FocusFirst()
            txtName.Focus()
        End Sub

        Protected Overrides Sub SaveClicked()
            Dim price As Decimal
            If Not Validators.TryParseMoney(txtPrice.Text, price) Then
                ShowError("Enter an amount like 50 or 100.00.", txtPrice)
                Return
            End If
            Dim extra As Integer
            If txtExtra.Text.Trim().Length > 0 AndAlso Not Validators.TryParseWhole(txtExtra.Text, extra) Then
                ShowError("Enter a whole number of minutes.", txtExtra)
                Return
            End If
            Dim a As New Addon With {.AddonId = _id, .Name = txtName.Text, .UnitLabel = txtUnit.Text, .Price = price, .ExtraMin = extra, .IsActive = chkActive.Checked}
            Try
                Dim r = _svc.Catalog.SaveAddon(_user, a)
                If Not r.Ok Then
                    Select Case r.Field
                        Case "name" : ShowError(r.Message, txtName)
                        Case "unit" : ShowError(r.Message, txtUnit)
                        Case "price" : ShowError(r.Message, txtPrice)
                        Case "extraMin" : ShowError(r.Message, txtExtra)
                        Case Else : ShowError(r.Message, Nothing)
                    End Select
                    Return
                End If
                RaiseEvent Saved(r.Value)
                CloseDrawer()
            Catch ex As Exception
                AppLog.Error("Saving an add-on failed.", ex)
                LsDialog.Error(FindForm(), "The add-on wasn't saved.", "LenSync couldn't reach the database. Nothing was changed.")
            End Try
        End Sub

    End Class

End Namespace
