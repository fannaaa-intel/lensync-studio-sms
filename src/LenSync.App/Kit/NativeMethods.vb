Option Strict On
Option Explicit On
Option Infer On

Imports System.Runtime.InteropServices

Namespace Kit

    ''' <summary>
    ''' Every Win32 call LenSync makes, in one place (v1.6). Used by the borderless main windows
    ''' (<see cref="BorderlessWindow"/>), rounded pop-ups (<see cref="Gfx.RoundWindow"/>), input cue banners and
    ''' Settings' redraw freeze.
    ''' </summary>
    Friend NotInheritable Class NativeMethods

        Private Sub New()
        End Sub

        ' ---------------------------------------------------------------- window styles (CreateParams)
        ''' <summary>Has a minimize box: the taskbar button minimizes and restores the window.</summary>
        Public Const WS_MINIMIZEBOX As Integer = &H20000
        ''' <summary>Has a maximize box: Win+Up and dragging to the top of the screen maximize it.</summary>
        Public Const WS_MAXIMIZEBOX As Integer = &H10000
        ''' <summary>Has a system menu: Alt+Space, Alt+F4 and the taskbar's window menu.</summary>
        Public Const WS_SYSMENU As Integer = &H80000
        ''' <summary>Class style: a soft shadow under the window.</summary>
        Public Const CS_DROPSHADOW As Integer = &H20000
        ''' <summary>Extended style: the window can be see-through (also child windows, Windows 8 and later).</summary>
        Public Const WS_EX_LAYERED As Integer = &H80000
        ''' <summary>SetLayeredWindowAttributes: use the alpha value.</summary>
        Public Const LWA_ALPHA As Integer = 2

        ' ---------------------------------------------------------------- messages
        Public Const WM_SETREDRAW As Integer = &HB
        Public Const WM_GETMINMAXINFO As Integer = &H24
        Public Const WM_NCHITTEST As Integer = &H84
        Public Const WM_NCLBUTTONDOWN As Integer = &HA1
        Public Const WM_MOUSEMOVE As Integer = &H200
        Public Const WM_LBUTTONDOWN As Integer = &H201
        Public Const WM_SYSCOMMAND As Integer = &H112
        Public Const EM_SETCUEBANNER As Integer = &H1501

        ' WM_SYSCOMMAND commands.
        Public Const SC_MINIMIZE As Integer = &HF020
        Public Const SC_MAXIMIZE As Integer = &HF030
        Public Const SC_RESTORE As Integer = &HF120

        ' ---------------------------------------------------------------- hit-test codes (WM_NCHITTEST)
        Public Const HTCLIENT As Integer = 1
        Public Const HTCAPTION As Integer = 2
        Public Const HTLEFT As Integer = 10
        Public Const HTRIGHT As Integer = 11
        Public Const HTTOP As Integer = 12
        Public Const HTTOPLEFT As Integer = 13
        Public Const HTTOPRIGHT As Integer = 14
        Public Const HTBOTTOM As Integer = 15
        Public Const HTBOTTOMLEFT As Integer = 16
        Public Const HTBOTTOMRIGHT As Integer = 17

        ' ---------------------------------------------------------------- DWM
        ''' <summary>DWMWA_WINDOW_CORNER_PREFERENCE (Windows 11 build 22000 and later).</summary>
        Public Const DWMWA_WINDOW_CORNER_PREFERENCE As Integer = 33
        ''' <summary>DWMWCP_ROUND: let Windows 11 round the window's corners.</summary>
        Public Const DWMWCP_ROUND As Integer = 2

        Public Const MONITOR_DEFAULTTONEAREST As Integer = 2

        <StructLayout(LayoutKind.Sequential)>
        Public Structure POINTAPI
            Public X As Integer
            Public Y As Integer
        End Structure

        <StructLayout(LayoutKind.Sequential)>
        Public Structure RECT
            Public Left As Integer
            Public Top As Integer
            Public Right As Integer
            Public Bottom As Integer
        End Structure

        ''' <summary>WM_GETMINMAXINFO's payload: where and how large a maximized window is, and its track sizes.</summary>
        <StructLayout(LayoutKind.Sequential)>
        Public Structure MINMAXINFO
            Public ptReserved As POINTAPI
            Public ptMaxSize As POINTAPI
            Public ptMaxPosition As POINTAPI
            Public ptMinTrackSize As POINTAPI
            Public ptMaxTrackSize As POINTAPI
        End Structure

        <StructLayout(LayoutKind.Sequential)>
        Public Structure MONITORINFO
            Public cbSize As Integer
            Public rcMonitor As RECT
            Public rcWork As RECT
            Public dwFlags As Integer
        End Structure

        ''' <summary>Releases the mouse so a WM_NCLBUTTONDOWN can start the system's own move or resize loop.</summary>
        <DllImport("user32.dll")>
        Public Shared Function ReleaseCapture() As <MarshalAs(UnmanagedType.Bool)> Boolean
        End Function

        <DllImport("user32.dll")>
        Public Shared Function SendMessage(hWnd As IntPtr, msg As Integer, wParam As IntPtr, lParam As IntPtr) As IntPtr
        End Function

        ''' <summary>String overload (EM_SETCUEBANNER).</summary>
        <DllImport("user32.dll", CharSet:=CharSet.Unicode)>
        Public Shared Function SendMessage(hWnd As IntPtr, msg As Integer, wParam As IntPtr, lParam As String) As IntPtr
        End Function

        ''' <summary>How see-through a WS_EX_LAYERED window is (alpha 0 to 255).</summary>
        <DllImport("user32.dll")>
        Public Shared Function SetLayeredWindowAttributes(hwnd As IntPtr, colorKey As Integer, alpha As Byte, flags As Integer) As <MarshalAs(UnmanagedType.Bool)> Boolean
        End Function

        ''' <summary>The monitor that holds most of the window.</summary>
        <DllImport("user32.dll")>
        Public Shared Function MonitorFromWindow(hwnd As IntPtr, flags As Integer) As IntPtr
        End Function

        ''' <summary>The monitor's full rectangle and its working area (without the taskbar).</summary>
        <DllImport("user32.dll")>
        Public Shared Function GetMonitorInfo(hMonitor As IntPtr, ByRef info As MONITORINFO) As <MarshalAs(UnmanagedType.Bool)> Boolean
        End Function

        <DllImport("dwmapi.dll")>
        Public Shared Function DwmSetWindowAttribute(hwnd As IntPtr, attr As Integer, ByRef value As Integer, size As Integer) As Integer
        End Function

        <DllImport("dwmapi.dll")>
        Public Shared Function DwmGetWindowAttribute(hwnd As IntPtr, attr As Integer, ByRef value As Integer, size As Integer) As Integer
        End Function

        ''' <summary>The signed x of a mouse message's lParam (negative on a monitor left of the main one).</summary>
        Public Shared Function SignedLoWord(lParam As IntPtr) As Integer
            Dim v = CInt(lParam.ToInt64() And &HFFFFL)
            Return If(v > &H7FFF, v - &H10000, v)
        End Function

        ''' <summary>The signed y of a mouse message's lParam (negative on a monitor above the main one).</summary>
        Public Shared Function SignedHiWord(lParam As IntPtr) As Integer
            Dim v = CInt((lParam.ToInt64() >> 16) And &HFFFFL)
            Return If(v > &H7FFF, v - &H10000, v)
        End Function

    End Class

End Namespace
