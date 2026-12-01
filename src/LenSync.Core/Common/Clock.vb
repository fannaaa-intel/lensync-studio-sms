Option Strict On
Option Explicit On
Option Infer On

Namespace Common

    ''' <summary>Source of "now" in studio-local time. Tests swap in a fixed clock.</summary>
    Public Interface IClock
        ReadOnly Property Now As DateTime
    End Interface

    ''' <summary>
    ''' The PC clock plus an offset taken from the database server, so every PC on the LAN agrees on "now"
    ''' (PLAN.md §6.4 past-time check; VERIFY R12).
    ''' </summary>
    Public NotInheritable Class SystemClock
        Implements IClock

        Private _offset As TimeSpan = TimeSpan.Zero

        Public ReadOnly Property Now As DateTime Implements IClock.Now
            Get
                Return DateTime.Now.Add(_offset)
            End Get
        End Property

        ''' <summary>How far the PC clock is behind (+) or ahead of (−) the server.</summary>
        Public ReadOnly Property Offset As TimeSpan
            Get
                Return _offset
            End Get
        End Property

        ''' <summary>Aligns this clock to the server's NOW(). Offsets under 2 seconds are ignored as noise.</summary>
        Public Sub SyncTo(serverNow As DateTime)
            Dim diff = serverNow - DateTime.Now
            _offset = If(Math.Abs(diff.TotalSeconds) < 2, TimeSpan.Zero, diff)
        End Sub

    End Class

    ''' <summary>A clock that only moves when told to. Used by unit tests.</summary>
    Public NotInheritable Class FixedClock
        Implements IClock

        Private _now As DateTime

        Public Sub New(start As DateTime)
            _now = start
        End Sub

        Public ReadOnly Property Now As DateTime Implements IClock.Now
            Get
                Return _now
            End Get
        End Property

        Public Sub Advance(by As TimeSpan)
            _now = _now.Add(by)
        End Sub

        Public Sub SetNow(value As DateTime)
            _now = value
        End Sub

    End Class

    ''' <summary>App-wide clock. Code reads <c>Clock.Now</c>; never <c>DateTime.Now</c>.</summary>
    Public NotInheritable Class Clock

        Private Sub New()
        End Sub

        Private Shared _current As IClock = New SystemClock()

        Public Shared Property Current As IClock
            Get
                Return _current
            End Get
            Set(value As IClock)
                _current = If(value, New SystemClock())
            End Set
        End Property

        Public Shared ReadOnly Property Now As DateTime
            Get
                Return _current.Now
            End Get
        End Property

        Public Shared ReadOnly Property Today As DateTime
            Get
                Return _current.Now.Date
            End Get
        End Property

    End Class

End Namespace
