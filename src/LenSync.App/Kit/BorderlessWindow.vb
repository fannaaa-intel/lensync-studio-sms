Option Strict On
Option Explicit On
Option Infer On

Imports System.Runtime.InteropServices

Namespace Kit

    ''' <summary>
    ''' Base for LenSync's full-window screens with a custom title bar (v1.6): no Windows frame, the window buttons
    ''' (<see cref="LsWindowButtons"/>) sit in the screen's own header, and the window still behaves like a normal one:
    '''   • the taskbar button minimizes and restores, Win+Up / drag-to-top maximize, Alt+Space and Alt+F4 work
    '''     (WS_MINIMIZEBOX, WS_MAXIMIZEBOX, WS_SYSMENU) and a soft shadow shows (CS_DROPSHADOW);
    '''   • dragging empty header space moves it with Aero Snap (<see cref="CaptionMouseDown"/>), double-click toggles maximize;
    '''   • maximized, it fills the working area of its own monitor, never the taskbar (WM_GETMINMAXINFO);
    '''   • in Normal state a 6 px band on every edge and corner resizes it, also over child controls (an IMessageFilter);
    '''   • Restore Down never leaves a window larger than the screen (85 % of the working area, centered);
    '''   • Windows 11 rounds its corners (DWM); Windows 10 keeps square corners.
    ''' A main window can ask before it closes (<see cref="ConfirmsExit"/>).
    ''' </summary>
    Public Class BorderlessWindow
        Inherits Form

        ''' <summary>Raised whenever WindowState changes, however it changed (button, snap, keyboard, taskbar).</summary>
        Public Event WindowStateChanged As EventHandler

        Private _lastState As FormWindowState = FormWindowState.Normal
        Private ReadOnly _edgeFilter As EdgeFilter
        Private _filterAdded As Boolean

        Public Sub New()
            FormBorderStyle = FormBorderStyle.None
            DoubleBuffered = True
            SetStyle(ControlStyles.ResizeRedraw, True)
            _edgeFilter = New EdgeFilter(Me)
        End Sub

        ''' <summary>The window buttons this window shows (Nothing until the subclass creates them).</summary>
        Public Property CaptionButtons As LsWindowButtons

        ''' <summary>
        ''' Creates the window buttons at the top-right corner of <paramref name="host"/> (anchored there, in front).
        ''' <paramref name="onDark"/>: True on a navy band, False on white.
        ''' </summary>
        Protected Function AddCaptionButtons(host As Control, onDark As Boolean) As LsWindowButtons
            Dim b As New LsWindowButtons(Me) With {.OnDark = onDark}
            host.Controls.Add(b)
            b.Location = New Point(host.ClientSize.Width - b.Width, 0)
            b.Anchor = AnchorStyles.Top Or AnchorStyles.Right
            b.BringToFront()
            CaptionButtons = b
            Return b
        End Function

        ''' <summary>True once Windows 11 accepted the rounded-corner preference (False on Windows 10).</summary>
        Public ReadOnly Property CornersRounded As Boolean

        Protected Overrides ReadOnly Property CreateParams As CreateParams
            Get
                Dim cp = MyBase.CreateParams
                cp.Style = cp.Style Or NativeMethods.WS_MINIMIZEBOX Or NativeMethods.WS_MAXIMIZEBOX Or NativeMethods.WS_SYSMENU
                cp.ClassStyle = cp.ClassStyle Or NativeMethods.CS_DROPSHADOW
                Return cp
            End Get
        End Property

        Protected Overrides Sub OnHandleCreated(e As EventArgs)
            MyBase.OnHandleCreated(e)
            _lastState = WindowState
            If Gfx.IsWindows11() Then
                Try
                    Dim pref = NativeMethods.DWMWCP_ROUND
                    _CornersRounded = NativeMethods.DwmSetWindowAttribute(Handle, NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE, pref, 4) = 0
                Catch ex As Exception
                    ' Older dwmapi: square corners.
                    _CornersRounded = False
                End Try
            End If
            If Not _filterAdded Then
                Application.AddMessageFilter(_edgeFilter)
                _filterAdded = True
            End If
        End Sub

        Protected Overrides Sub OnHandleDestroyed(e As EventArgs)
            If _filterAdded Then
                Application.RemoveMessageFilter(_edgeFilter)
                _filterAdded = False
            End If
            MyBase.OnHandleDestroyed(e)
        End Sub

        ' ---------------------------------------------------------------- maximize, restore, drag
        Public Sub ToggleMaximize()
            WindowState = If(WindowState = FormWindowState.Maximized, FormWindowState.Normal, FormWindowState.Maximized)
        End Sub

        ''' <summary>Starts the system's own move loop, so Aero Snap and drag-to-top work.</summary>
        Public Sub BeginDrag()
            If Not IsHandleCreated Then Return
            NativeMethods.ReleaseCapture()
            NativeMethods.SendMessage(Handle, NativeMethods.WM_NCLBUTTONDOWN, New IntPtr(NativeMethods.HTCAPTION), IntPtr.Zero)
        End Sub

        ''' <summary>
        ''' Call from a MouseDown on empty header space (a title band, the sidebar's logo row): a left press drags the
        ''' window, a left double-click toggles maximize. Does nothing outside a <see cref="BorderlessWindow"/>.
        ''' </summary>
        Public Shared Sub CaptionMouseDown(source As Control, e As MouseEventArgs)
            If e.Button <> MouseButtons.Left Then Return
            Dim w = TryCast(source.FindForm(), BorderlessWindow)
            If w Is Nothing Then Return
            If e.Clicks >= 2 Then
                w.ToggleMaximize()
            Else
                w.BeginDrag()
            End If
        End Sub

        ''' <summary>
        ''' How far a drawer opening in <paramref name="host"/> keeps clear of the top: the window buttons' height when
        ''' the host reaches the window's right edge (where the buttons are), else 0.
        ''' </summary>
        Public Shared Function CaptionReserve(host As Control) As Integer
            Dim w = TryCast(host.FindForm(), BorderlessWindow)
            If w Is Nothing OrElse w.CaptionButtons Is Nothing OrElse Not w.CaptionButtons.Visible Then Return 0
            Dim r = w.RectangleToClient(host.RectangleToScreen(host.ClientRectangle))
            Return If(r.Right >= w.ClientSize.Width - 2 AndAlso r.Top <= 2, w.CaptionButtons.Height, 0)
        End Function

        Protected Overrides Sub OnResize(e As EventArgs)
            MyBase.OnResize(e)
            If WindowState = _lastState Then Return
            Dim was = _lastState
            _lastState = WindowState
            ' WinForms re-applies its remembered size right after this, so the fit runs once it has.
            If was = FormWindowState.Maximized AndAlso WindowState = FormWindowState.Normal AndAlso IsHandleCreated Then
                BeginInvoke(New Action(AddressOf FitRestoredBounds))
            End If
            RaiseEvent WindowStateChanged(Me, EventArgs.Empty)
        End Sub

        ''' <summary>A restored window that doesn't fit its monitor's working area becomes 85 % of it, centered.</summary>
        Private Sub FitRestoredBounds()
            If IsDisposed OrElse WindowState <> FormWindowState.Normal Then Return
            Dim wa = Screen.FromHandle(Handle).WorkingArea
            If Width <= wa.Width AndAlso Height <= wa.Height Then Return
            Dim w = Math.Min(wa.Width, Math.Max(MinimumSize.Width, CInt(wa.Width * 0.85)))
            Dim h = Math.Min(wa.Height, Math.Max(MinimumSize.Height, CInt(wa.Height * 0.85)))
            Bounds = New Rectangle(wa.Left + (wa.Width - w) \ 2, wa.Top + (wa.Height - h) \ 2, w, h)
        End Sub

        ' ---------------------------------------------------------------- window messages
        Protected Overrides Sub WndProc(ByRef m As Message)
            Select Case m.Msg
                Case NativeMethods.WM_GETMINMAXINFO
                    MyBase.WndProc(m)   ' WinForms applies MinimumSize first
                    FitMaximizeToWorkingArea(m.LParam)
                    Return
                Case NativeMethods.WM_NCHITTEST
                    MyBase.WndProc(m)
                    If m.Result.ToInt64() = NativeMethods.HTCLIENT Then
                        Dim screenPt As New Point(NativeMethods.SignedLoWord(m.LParam), NativeMethods.SignedHiWord(m.LParam))
                        Dim hit = EdgeHit(PointToClient(screenPt))
                        If hit <> NativeMethods.HTCLIENT Then m.Result = New IntPtr(hit)
                    End If
                    Return
            End Select
            MyBase.WndProc(m)
        End Sub

        ''' <summary>Maximized = the working area of the window's own monitor (position relative to that monitor).</summary>
        Private Sub FitMaximizeToWorkingArea(lParam As IntPtr)
            Dim monitor = NativeMethods.MonitorFromWindow(Handle, NativeMethods.MONITOR_DEFAULTTONEAREST)
            If monitor = IntPtr.Zero Then Return
            Dim info As New NativeMethods.MONITORINFO With {.cbSize = Marshal.SizeOf(GetType(NativeMethods.MONITORINFO))}
            If Not NativeMethods.GetMonitorInfo(monitor, info) Then Return
            Dim mmi = DirectCast(Marshal.PtrToStructure(lParam, GetType(NativeMethods.MINMAXINFO)), NativeMethods.MINMAXINFO)
            mmi.ptMaxPosition.X = info.rcWork.Left - info.rcMonitor.Left
            mmi.ptMaxPosition.Y = info.rcWork.Top - info.rcMonitor.Top
            mmi.ptMaxSize.X = info.rcWork.Right - info.rcWork.Left
            mmi.ptMaxSize.Y = info.rcWork.Bottom - info.rcWork.Top
            Marshal.StructureToPtr(mmi, lParam, False)
        End Sub

        ''' <summary>The resize code for a point in client coordinates, or HTCLIENT (always HTCLIENT unless Normal).</summary>
        Friend Function EdgeHit(p As Point) As Integer
            If WindowState <> FormWindowState.Normal Then Return NativeMethods.HTCLIENT
            Dim b = Theme.Dpi(Theme.ResizeBorder)
            Dim w = ClientSize.Width, h = ClientSize.Height
            If p.X < 0 OrElse p.Y < 0 OrElse p.X >= w OrElse p.Y >= h Then Return NativeMethods.HTCLIENT
            Dim left = p.X < b, right = p.X >= w - b, top = p.Y < b, bottom = p.Y >= h - b
            If top AndAlso left Then Return NativeMethods.HTTOPLEFT
            If top AndAlso right Then Return NativeMethods.HTTOPRIGHT
            If bottom AndAlso left Then Return NativeMethods.HTBOTTOMLEFT
            If bottom AndAlso right Then Return NativeMethods.HTBOTTOMRIGHT
            If left Then Return NativeMethods.HTLEFT
            If right Then Return NativeMethods.HTRIGHT
            If top Then Return NativeMethods.HTTOP
            If bottom Then Return NativeMethods.HTBOTTOM
            Return NativeMethods.HTCLIENT
        End Function

        Private Shared Function CursorFor(hit As Integer) As Cursor
            Select Case hit
                Case NativeMethods.HTLEFT, NativeMethods.HTRIGHT : Return Cursors.SizeWE
                Case NativeMethods.HTTOP, NativeMethods.HTBOTTOM : Return Cursors.SizeNS
                Case NativeMethods.HTTOPLEFT, NativeMethods.HTBOTTOMRIGHT : Return Cursors.SizeNWSE
                Case Else : Return Cursors.SizeNESW
            End Select
        End Function

        ''' <summary>
        ''' Resizing over child controls that cover the window's edges (the sidebar, status bar, views): the band is
        ''' checked on every mouse move and press aimed at a control of this window.
        ''' </summary>
        Private NotInheritable Class EdgeFilter
            Implements IMessageFilter

            Private ReadOnly _w As BorderlessWindow

            Public Sub New(w As BorderlessWindow)
                _w = w
            End Sub

            Public Function PreFilterMessage(ByRef m As Message) As Boolean Implements IMessageFilter.PreFilterMessage
                If m.Msg <> NativeMethods.WM_MOUSEMOVE AndAlso m.Msg <> NativeMethods.WM_LBUTTONDOWN Then Return False
                If _w.IsDisposed OrElse Not _w.IsHandleCreated OrElse _w.WindowState <> FormWindowState.Normal Then Return False
                If m.HWnd = _w.Handle Then Return False   ' the form's own surface uses WM_NCHITTEST
                Dim c = Control.FromHandle(m.HWnd)
                If c Is Nothing OrElse c.FindForm() IsNot _w Then Return False
                Dim hit = _w.EdgeHit(_w.PointToClient(Cursor.Position))
                If hit = NativeMethods.HTCLIENT Then Return False
                If m.Msg = NativeMethods.WM_MOUSEMOVE Then
                    Cursor.Current = CursorFor(hit)
                Else
                    NativeMethods.ReleaseCapture()
                    NativeMethods.SendMessage(_w.Handle, NativeMethods.WM_NCLBUTTONDOWN, New IntPtr(hit), IntPtr.Zero)
                End If
                Return True
            End Function
        End Class

        ' ---------------------------------------------------------------- closing
        ''' <summary>True for a main window that asks "Are you sure you want to exit?" when the user closes it.</summary>
        Protected Overridable ReadOnly Property ConfirmsExit As Boolean
            Get
                Return False
            End Get
        End Property

        ''' <summary>True when this close is a sign-out (back to the sign-in screen), which never asks.</summary>
        Protected Overridable Function IsSigningOut() As Boolean
            Return False
        End Function

        ''' <summary>
        ''' Asks before the user closes a main window (Close button, Alt+F4, the taskbar). It asks BEFORE the base call,
        ''' so a "No" leaves the window's own FormClosing handlers unrun. Sign-outs, Windows shutting down and code
        ''' closes for other reasons never ask.
        ''' </summary>
        Protected Overrides Sub OnFormClosing(e As FormClosingEventArgs)
            If ConfirmsExit AndAlso Not e.Cancel AndAlso e.CloseReason = CloseReason.UserClosing AndAlso Not IsSigningOut() Then
                If Not LsDialog.Confirm(Me, "Are you sure you want to exit?", "LenSync closes and you are signed out. Anything you've saved stays saved.", "Exit", "Stay") Then
                    e.Cancel = True
                    Return
                End If
            End If
            MyBase.OnFormClosing(e)
        End Sub

    End Class

End Namespace
