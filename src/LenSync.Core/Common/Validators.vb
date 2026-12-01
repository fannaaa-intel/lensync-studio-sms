Option Strict On
Option Explicit On
Option Infer On

Imports System.Text
Imports System.Text.RegularExpressions

Namespace Common

    ''' <summary>Input rules shared by every form and service. Pure functions, unit-tested.</summary>
    Public NotInheritable Class Validators

        Private Sub New()
        End Sub

        Public Const PasswordMinLength As Integer = 8
        Public Const PasswordMaxLength As Integer = 72   ' BCrypt ignores bytes past 72
        Public Const UsernameMinLength As Integer = 3
        Public Const UsernameMaxLength As Integer = 40

        Private Shared ReadOnly EmailPattern As New Regex("^[^@\s]+@[^@\s]+\.[^@\s]{2,}$", RegexOptions.CultureInvariant)
        Private Shared ReadOnly UsernamePattern As New Regex("^[a-z0-9._]+$", RegexOptions.CultureInvariant)
        Private Shared ReadOnly PrefixPattern As New Regex("^[A-Z]{1,4}$", RegexOptions.CultureInvariant)
        Private Shared ReadOnly DbNamePattern As New Regex("^[A-Za-z0-9_]{1,64}$", RegexOptions.CultureInvariant)
        Private Shared ReadOnly PhonePattern As New Regex("^[0-9 +()\-]{7,20}$", RegexOptions.CultureInvariant)

        ''' <summary>
        ''' Normalizes a Philippine mobile number to <c>09XXXXXXXXX</c>.
        ''' Accepts 09XXXXXXXXX, +639XXXXXXXXX, 639XXXXXXXXX and 9XXXXXXXXX with spaces, dashes or brackets.
        ''' Returns Nothing when the input isn't a PH mobile number.
        ''' </summary>
        Public Shared Function NormalizeMobile(input As String) As String
            If String.IsNullOrWhiteSpace(input) Then Return Nothing
            Dim raw = input.Trim()
            Dim plus = raw.StartsWith("+", StringComparison.Ordinal)
            Dim digits As New StringBuilder()
            For Each ch In raw
                If Char.IsDigit(ch) Then
                    digits.Append(ch)
                ElseIf ch = " "c OrElse ch = "-"c OrElse ch = "("c OrElse ch = ")"c OrElse ch = "."c OrElse (ch = "+"c AndAlso digits.Length = 0) Then
                    Continue For
                Else
                    Return Nothing
                End If
            Next
            Dim d = digits.ToString()
            If plus AndAlso Not d.StartsWith("63", StringComparison.Ordinal) Then Return Nothing
            If d.Length = 12 AndAlso d.StartsWith("639", StringComparison.Ordinal) Then d = "0" & d.Substring(2)
            If d.Length = 10 AndAlso d.StartsWith("9", StringComparison.Ordinal) Then d = "0" & d
            If d.Length = 11 AndAlso d.StartsWith("09", StringComparison.Ordinal) Then Return d
            Return Nothing
        End Function

        ''' <summary>Formats a normalized mobile number for display: <c>0917 555 0140</c>.</summary>
        Public Shared Function FormatMobile(normalized As String) As String
            If normalized Is Nothing OrElse normalized.Length <> 11 Then Return If(normalized, String.Empty)
            Return normalized.Substring(0, 4) & " " & normalized.Substring(4, 3) & " " & normalized.Substring(7)
        End Function

        Public Shared Function IsValidEmail(input As String) As Boolean
            If String.IsNullOrWhiteSpace(input) Then Return False
            Dim s = input.Trim()
            Return s.Length <= 120 AndAlso EmailPattern.IsMatch(s)
        End Function

        ''' <summary>Landline or mobile, loosely: 7–20 characters of digits, spaces, + ( ) -.</summary>
        Public Shared Function IsValidPhone(input As String) As Boolean
            If String.IsNullOrWhiteSpace(input) Then Return False
            Return PhonePattern.IsMatch(input.Trim())
        End Function

        ''' <summary>Usernames are stored lower-case.</summary>
        Public Shared Function NormalizeUsername(input As String) As String
            Return If(input, String.Empty).Trim().ToLowerInvariant()
        End Function

        ''' <summary>Returns Nothing when valid, otherwise a message for the user.</summary>
        Public Shared Function CheckUsername(input As String) As String
            Dim u = NormalizeUsername(input)
            If u.Length = 0 Then Return "Enter a username."
            If u.Length < UsernameMinLength Then Return $"Use at least {UsernameMinLength} characters."
            If u.Length > UsernameMaxLength Then Return $"Use at most {UsernameMaxLength} characters."
            If Not UsernamePattern.IsMatch(u) Then Return "Use letters, numbers, dots or underscores only."
            Return Nothing
        End Function

        ''' <summary>
        ''' Password rule (PLAN.md §14): at least 8 characters with at least one letter and one digit.
        ''' Returns Nothing when valid, otherwise a message for the user.
        ''' </summary>
        Public Shared Function CheckPassword(password As String) As String
            If String.IsNullOrEmpty(password) Then Return "Enter a password."
            If password.Length < PasswordMinLength Then Return $"Use at least {PasswordMinLength} characters."
            If Encoding.UTF8.GetByteCount(password) > PasswordMaxLength Then Return "That password is too long."
            If Not password.Any(Function(c) Char.IsLetter(c)) Then Return "Add at least one letter."
            If Not password.Any(Function(c) Char.IsDigit(c)) Then Return "Add at least one number."
            Return Nothing
        End Function

        ''' <summary>Reference prefix for codes like LS-2612-0042: 1–4 capital letters.</summary>
        Public Shared Function IsValidRefPrefix(input As String) As Boolean
            Return input IsNot Nothing AndAlso PrefixPattern.IsMatch(input)
        End Function

        ''' <summary>Database names are used as identifiers, so they are limited to letters, digits and underscore.</summary>
        Public Shared Function IsValidDatabaseName(input As String) As Boolean
            Return input IsNot Nothing AndAlso DbNamePattern.IsMatch(input)
        End Function

        ''' <summary>Reads a peso amount typed by staff: "800", "1,200.50", "₱ 450". At most 2 decimals, not negative.</summary>
        Public Shared Function TryParseMoney(input As String, ByRef value As Decimal) As Boolean
            value = 0D
            If String.IsNullOrWhiteSpace(input) Then Return False
            Dim s = input.Trim().Replace("₱", "").Replace("PHP", "").Replace("php", "").Replace(",", "").Trim()
            Dim d As Decimal
            If Not Decimal.TryParse(s, Globalization.NumberStyles.AllowDecimalPoint, Globalization.CultureInfo.InvariantCulture, d) Then Return False
            If d < 0 OrElse Decimal.Round(d, 2) <> d Then Return False
            value = d
            Return True
        End Function

        ''' <summary>Reads a whole number (no sign, no decimals).</summary>
        Public Shared Function TryParseWhole(input As String, ByRef value As Integer) As Boolean
            value = 0
            If String.IsNullOrWhiteSpace(input) Then Return False
            Return Integer.TryParse(input.Trim(), Globalization.NumberStyles.None, Globalization.CultureInfo.InvariantCulture, value)
        End Function

        ''' <summary>Display format for money: ₱1,200.00.</summary>
        Public Shared Function FormatMoney(value As Decimal) As String
            Return "₱" & value.ToString("#,##0.00", Globalization.CultureInfo.InvariantCulture)
        End Function

        ''' <summary>Trims and turns blank strings into Nothing (for optional columns).</summary>
        Public Shared Function Clean(input As String) As String
            If input Is Nothing Then Return Nothing
            Dim t = input.Trim()
            Return If(t.Length = 0, Nothing, t)
        End Function

    End Class

End Namespace
