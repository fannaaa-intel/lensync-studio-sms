Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.App.Kit
Imports LenSync.App.Shell
Imports LenSync.Core.Common
Imports LenSync.Core.Models

Namespace Drawers

    ''' <summary>Add or rename a photographer. Photographers are optional labels on a booking, not logins.</summary>
    Public NotInheritable Class PhotographerDrawer
        Inherits FormDrawer

        Private ReadOnly _svc As AppServices
        Private ReadOnly _user As SessionUser
        Private ReadOnly _existing As Photographer
        Private ReadOnly txtName As New LsInput With {.LabelText = "Full name", .Required = True, .MaxLength = 120}
        Private ReadOnly chkActive As New LsCheck With {.Text = "Active (can be assigned)", .Checked = True}

        Public Event Saved(photographerId As Integer)

        Public Sub New(svc As AppServices, user As SessionUser, existing As Photographer)
            MyBase.New(420)
            _svc = svc
            _user = user
            _existing = existing
            Title = If(existing Is Nothing, "Add a photographer", "Edit photographer")
            Subtitle = If(existing Is Nothing, "Optional, assignable to a booking", existing.FullName)
            FooterHint = "Photographers are deactivated, never deleted."
            btnSave.Text = If(existing Is Nothing, "Add photographer", "Save changes")
            If existing IsNot Nothing Then
                txtName.Text = existing.FullName
                chkActive.Checked = existing.IsActive
            End If
            Section("Photographer")
            Stack(txtName)
            Stack(chkActive, 12)
        End Sub

        Public Sub FocusFirst()
            txtName.Focus()
        End Sub

        Protected Overrides Sub SaveClicked()
            Dim p As New Photographer With {.PhotographerId = If(_existing Is Nothing, 0, _existing.PhotographerId), .FullName = txtName.Text, .IsActive = chkActive.Checked}
            Try
                Dim r = _svc.StudioSettings.SavePhotographer(_user, p)
                If Not r.Ok Then
                    ShowError(r.Message, If(r.Field = "fullName", txtName, Nothing))
                    Return
                End If
                RaiseEvent Saved(r.Value)
                CloseDrawer()
            Catch ex As Exception
                AppLog.Error("Saving a photographer failed.", ex)
                LsDialog.Error(FindForm(), "The photographer wasn't saved.", "LenSync couldn't reach the database. Nothing was changed.")
            End Try
        End Sub

    End Class

End Namespace
