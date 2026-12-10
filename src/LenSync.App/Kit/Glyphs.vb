Option Strict On
Option Explicit On
Option Infer On

Namespace Kit

    ''' <summary>
    ''' Segoe MDL2 Assets code points (built into Windows 10/11). No PNG icon packs (PLAN.md §8.2).
    ''' </summary>
    Public NotInheritable Class Glyphs

        Private Sub New()
        End Sub

        ' Window buttons (custom title bar, v1.6). Close uses the existing Close glyph (E8BB).
        Public Const ChromeMinimize As String = ChrW(&HE921)
        Public Const ChromeMaximize As String = ChrW(&HE922)
        Public Const ChromeRestore As String = ChrW(&HE923)

        Public Const Home As String = ChrW(&HE80F)
        Public Const Calendar As String = ChrW(&HE787)
        Public Const CalendarDay As String = ChrW(&HE8BF)
        Public Const CalendarWeek As String = ChrW(&HE8C0)
        Public Const Clock As String = ChrW(&HE823)
        Public Const List As String = ChrW(&HE8FD)
        Public Const People As String = ChrW(&HE716)
        Public Const Contact As String = ChrW(&HE77B)
        Public Const Camera As String = ChrW(&HE722)
        Public Const Report As String = ChrW(&HE9F9)
        Public Const Settings As String = ChrW(&HE713)
        Public Const Search As String = ChrW(&HE721)
        Public Const Add As String = ChrW(&HE710)
        Public Const Close As String = ChrW(&HE8BB)
        Public Const Cancel As String = ChrW(&HE711)
        Public Const Check As String = ChrW(&HE73E)
        Public Const Lock As String = ChrW(&HE72E)
        Public Const Unlock As String = ChrW(&HE785)
        Public Const SignOut As String = ChrW(&HF3B1)
        Public Const View As String = ChrW(&HE890)
        Public Const Hide As String = ChrW(&HED1A)
        Public Const Info As String = ChrW(&HE946)
        Public Const Warning As String = ChrW(&HE7BA)
        Public Const ErrorBadge As String = ChrW(&HEA39)
        Public Const Completed As String = ChrW(&HE930)
        Public Const Refresh As String = ChrW(&HE72C)
        Public Const ChevronLeft As String = ChrW(&HE76B)
        Public Const ChevronRight As String = ChrW(&HE76C)
        Public Const ChevronDown As String = ChrW(&HE70D)
        Public Const Forward As String = ChrW(&HE72A)
        Public Const Back As String = ChrW(&HE72B)
        Public Const Network As String = ChrW(&HE968)
        Public Const Key As String = ChrW(&HE8D7)
        Public Const Shop As String = ChrW(&HE719)
        Public Const Copy As String = ChrW(&HE8C8)
        Public Const Print As String = ChrW(&HE749)
        Public Const Save As String = ChrW(&HE74E)
        Public Const Edit As String = ChrW(&HE70F)
        Public Const Message As String = ChrW(&HE8BD)
        Public Const Mail As String = ChrW(&HE715)
        Public Const Send As String = ChrW(&HE724)
        Public Const Pending As String = ChrW(&HE916)
        Public Const Stats As String = ChrW(&HE9D2)
        Public Const Picture As String = ChrW(&HE8B9)      ' v1.7 poster: backdrop
        Public Const Tiles As String = ChrW(&HE80A)        ' v1.7: card view

    End Class

End Namespace
