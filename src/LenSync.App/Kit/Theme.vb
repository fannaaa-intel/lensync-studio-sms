Option Strict On
Option Explicit On
Option Infer On

Namespace Kit

    ''' <summary>
    ''' LenSync design tokens (PLAN.md §8.2, v1.3). Navy and white, minimalist: one navy hue for the brand
    ''' (sidebar, primary actions, headings) on white surfaces, with cool navy-tinted greys for text, borders
    ''' and backgrounds, plus one small gold accent for "now" (see Gold below). No other hues. Meaning never depends on color: text, glyphs, weight, outline vs fill and
    ''' hatching carry it. Every color, font and size used by the UI lives here.
    ''' The token names are roles kept from v1.2 (Ink = the navy brand color, Charcoal = body text, and so on),
    ''' so no control needs to know which palette is in use.
    ''' </summary>
    Public NotInheritable Class Theme

        Private Sub New()
        End Sub

        ' ---------------------------------------------------------------- palette (contrast on White in brackets)
        Public Shared ReadOnly Ink As Color = ColorTranslator.FromHtml("#102A4C")        ' Navy: sidebar, primary buttons, headings (14.4:1)
        Public Shared ReadOnly Charcoal As Color = ColorTranslator.FromHtml("#243B5E")   ' Navy 700: body text, primary hover (11.2:1)
        Public Shared ReadOnly Slate As Color = ColorTranslator.FromHtml("#5A6B85")      ' secondary text (5.4:1, AA)
        Public Shared ReadOnly Silver As Color = ColorTranslator.FromHtml("#97A6BB")     ' borders, disabled text
        Public Shared ReadOnly Mist As Color = ColorTranslator.FromHtml("#E1E7EF")       ' dividers, card borders
        Public Shared ReadOnly Snow As Color = ColorTranslator.FromHtml("#F4F7FB")       ' page background
        Public Shared ReadOnly White As Color = Color.White                              ' cards, inputs

        ' Interaction shades (navy family) so hover and press never need a new hue.
        Public Shared ReadOnly InkPressed As Color = ColorTranslator.FromHtml("#0A1C33")
        Public Shared ReadOnly SnowHover As Color = ColorTranslator.FromHtml("#EAF0F7")
        Public Shared ReadOnly MistPressed As Color = ColorTranslator.FromHtml("#D8E1EC")
        Public Shared ReadOnly InkRaised As Color = ColorTranslator.FromHtml("#1B3A63")   ' hover on the navy sidebar
        Public Shared ReadOnly InkLine As Color = ColorTranslator.FromHtml("#234069")     ' dividers on the navy sidebar
        Public Shared ReadOnly OnInkMuted As Color = ColorTranslator.FromHtml("#A9BCD6")  ' secondary text on navy (7.4:1)

        ' Accent: warm "golden hour" gold, the one color beside navy (v1.3). Balance on screen: about 50 % white,
        ' 35 % navy (sidebar, page and drawer title bands, table headers, KPI cards, status bar), 15 % gold.
        ' Gold means FOCUS: the main action (primary buttons), where you are (active tab, today, now) and the
        ' current pick in the booking flow (chosen day and time). Never a status and never body text on white.
        ' Gold is for navy backgrounds and for fills behind navy text (navy on Gold 7.4:1);
        ' GoldDeep is for lines and rings on white (3.8:1, enough for graphics).
        Public Shared ReadOnly Gold As Color = ColorTranslator.FromHtml("#E0B455")
        Public Shared ReadOnly GoldHover As Color = ColorTranslator.FromHtml("#E9C677")
        Public Shared ReadOnly GoldPressed As Color = ColorTranslator.FromHtml("#C99A3A")
        Public Shared ReadOnly GoldDeep As Color = ColorTranslator.FromHtml("#A97A1C")

        ''' <summary>Thickness of the gold rule under navy title bands and under the active tab (96-dpi px).</summary>
        Public Const AccentRule As Integer = 3

        ' v1.4 modern surfaces: every shade below is mixed from the navy, white and gold above (no new hues).
        ''' <summary>Darkest stop of navy gradients (brand panels, title bands, KPI cards).</summary>
        Public Shared ReadOnly InkDeep As Color = ColorTranslator.FromHtml("#0A1C35")
        ''' <summary>Lightest stop of navy gradients.</summary>
        Public Shared ReadOnly InkLift As Color = ColorTranslator.FromHtml("#1E3F6C")
        ''' <summary>Frosted-glass fill and edge of chips and cards drawn on navy.</summary>
        Public Shared ReadOnly GlassOnInk As Color = Color.FromArgb(20, 255, 255, 255)
        Public Shared ReadOnly GlassLineOnInk As Color = Color.FromArgb(44, 255, 255, 255)
        ''' <summary>Soft gold ring around the focused input (gold means focus).</summary>
        Public Shared ReadOnly FocusHalo As Color = ColorTranslator.FromHtml("#F5E3B5")
        ''' <summary>Fill of an input that is not focused (it turns white on focus).</summary>
        Public Shared ReadOnly InputFill As Color = ColorTranslator.FromHtml("#F8FAFD")
        ''' <summary>Grid row under the mouse, and the selected grid row (navy tints, navy text stays readable).</summary>
        Public Shared ReadOnly RowHover As Color = ColorTranslator.FromHtml("#F2F6FB")
        Public Shared ReadOnly RowSelected As Color = ColorTranslator.FromHtml("#E3EBF6")
        ''' <summary>Light gold wash behind navy text (today / chosen highlights on white).</summary>
        Public Shared ReadOnly GoldWash As Color = ColorTranslator.FromHtml("#FBF4E2")

        ' ---------------------------------------------------------------- window buttons (v1.6 custom title bar)
        ''' <summary>Minimize / maximize hover and press on navy (a soft white tint) and on white (light gray).</summary>
        Public Shared ReadOnly CaptionHoverOnInk As Color = Color.FromArgb(30, 255, 255, 255)
        Public Shared ReadOnly CaptionPressedOnInk As Color = Color.FromArgb(52, 255, 255, 255)
        Public Shared ReadOnly CaptionHoverOnWhite As Color = Mist
        Public Shared ReadOnly CaptionPressedOnWhite As Color = MistPressed
        ''' <summary>
        ''' Close hover and press: the Windows close red with a white glyph. The one hue outside the palette, allowed on
        ''' the close button only (PLAN.md §14, v1.6), because every Windows user reads it as "close the app".
        ''' </summary>
        Public Shared ReadOnly CaptionCloseHover As Color = ColorTranslator.FromHtml("#E81123")
        Public Shared ReadOnly CaptionClosePressed As Color = ColorTranslator.FromHtml("#B50E1C")
        ''' <summary>Window button size (96-dpi px, Windows' own caption buttons are 46 × 32) and the resize band.</summary>
        Public Const CaptionButtonWidth As Integer = 46
        Public Const CaptionButtonHeight As Integer = 32
        Public Const ResizeBorder As Integer = 6

        ' ---------------------------------------------------------------- typography (Segoe UI only)
        Public Const FontFamilyName As String = "Segoe UI"
        Public Const FontFamilySemibold As String = "Segoe UI Semibold"
        Public Const GlyphFontName As String = "Segoe MDL2 Assets"

        Public Shared ReadOnly Body As New Font(FontFamilyName, 10.0F, FontStyle.Regular)
        Public Shared ReadOnly BodyBold As New Font(FontFamilySemibold, 10.0F, FontStyle.Regular)
        Public Shared ReadOnly Label As New Font(FontFamilySemibold, 9.0F, FontStyle.Regular)
        Public Shared ReadOnly Small As New Font(FontFamilyName, 9.0F, FontStyle.Regular)
        Public Shared ReadOnly Caption As New Font(FontFamilySemibold, 8.0F, FontStyle.Regular)
        Public Shared ReadOnly Hint As New Font(FontFamilyName, 8.5F, FontStyle.Regular)
        Public Shared ReadOnly Nav As New Font(FontFamilySemibold, 10.0F, FontStyle.Regular)
        Public Shared ReadOnly Button As New Font(FontFamilySemibold, 9.75F, FontStyle.Regular)
        Public Shared ReadOnly TitleSmall As New Font(FontFamilySemibold, 13.0F, FontStyle.Regular)
        Public Shared ReadOnly Title As New Font(FontFamilySemibold, 18.0F, FontStyle.Regular)
        Public Shared ReadOnly TitleLarge As New Font(FontFamilySemibold, 22.0F, FontStyle.Regular)
        Public Shared ReadOnly Wordmark As New Font(FontFamilySemibold, 12.0F, FontStyle.Regular)
        Public Shared ReadOnly WordmarkLarge As New Font(FontFamilySemibold, 26.0F, FontStyle.Regular)
        ''' <summary>Day numbers in the full-size availability calendar.</summary>
        Public Shared ReadOnly DayNumber As New Font(FontFamilyName, 12.0F, FontStyle.Regular)
        ''' <summary>Large one-off values: a temporary password, the lock screen's clock.</summary>
        Public Shared ReadOnly Display As New Font(FontFamilySemibold, 24.0F, FontStyle.Regular)
        ''' <summary>Big headline on the sign-in brand panel.</summary>
        Public Shared ReadOnly Hero As New Font(FontFamilySemibold, 30.0F, FontStyle.Regular)
        ''' <summary>Large page heading on the sign-in form ("Welcome back").</summary>
        Public Shared ReadOnly Heading As New Font(FontFamilySemibold, 24.0F, FontStyle.Regular)

        Private Shared ReadOnly GlyphCache As New Dictionary(Of Single, Font)

        ''' <summary>Segoe MDL2 Assets at a point size (cached).</summary>
        Public Shared Function GlyphFont(sizePt As Single) As Font
            SyncLock GlyphCache
                Dim f As Font = Nothing
                If Not GlyphCache.TryGetValue(sizePt, f) Then
                    f = New Font(GlyphFontName, sizePt, FontStyle.Regular)
                    GlyphCache(sizePt) = f
                End If
                Return f
            End SyncLock
        End Function

        ' ---------------------------------------------------------------- sizes (96-dpi values; wrap with Dpi())
        Public Const RadiusSmall As Integer = 10
        Public Const Radius As Integer = 14
        Public Const RadiusLarge As Integer = 18
        Public Const ButtonHeight As Integer = 40
        Public Const ButtonMinWidth As Integer = 112
        Public Const InputHeight As Integer = 40
        Public Const FieldLabelHeight As Integer = 22
        Public Const FieldErrorHeight As Integer = 22
        Public Const Pad As Integer = 24
        Public Const Gap As Integer = 12
        ''' <summary>Left sidebar (v1.5): expanded with names, collapsed to glyphs only.</summary>
        Public Const SideNavWidth As Integer = 220
        Public Const SideNavCollapsedWidth As Integer = 72
        ''' <summary>Below this client width (96 dpi) the sidebar starts collapsed, until the user toggles it.</summary>
        Public Const SideNavAutoCollapseBelow As Integer = 1360
        Public Const StatusBarHeight As Integer = 30
        Public Const InspectorWidth As Integer = 340
        Public Const FormColumnWidth As Integer = 460

        ' ---------------------------------------------------------------- motion (all under 250 ms)
        Public Const FrameMs As Integer = 15
        Public Const OpenMs As Integer = 200
        Public Const CloseMs As Integer = 150
        Public Const ShakeMs As Integer = 240
        Public Const HoverMs As Integer = 140
        Public Const SlideMs As Integer = 240
        Public Const CountUpMs As Integer = 650
        ''' <summary>Staggered fade-in of the sign-in brand panel.</summary>
        Public Const IntroMs As Integer = 1100
        Public Const ToastVisibleMs As Integer = 3200
        Public Const SuccessAutoCloseMs As Integer = 2500

        ' ---------------------------------------------------------------- formats (CLAUDE.md conventions)
        Public Const DateFormat As String = "MMM d, yyyy"
        Public Const LongDateFormat As String = "dddd, MMM d, yyyy"
        Public Const TimeFormat As String = "h:mm tt"

        ' ---------------------------------------------------------------- DPI
        Private Shared _scale As Single = 0

        ''' <summary>Screen scale (1.0 at 100 %, 1.5 at 150 %). The app is system-DPI aware (app.manifest).</summary>
        Public Shared ReadOnly Property DpiScale As Single
            Get
                If _scale <= 0 Then
                    Using g = Graphics.FromHwnd(IntPtr.Zero)
                        _scale = g.DpiX / 96.0F
                    End Using
                End If
                Return _scale
            End Get
        End Property

        ''' <summary>Converts a 96-dpi pixel value to device pixels. Use for every size set in code.</summary>
        Public Shared Function Dpi(value As Integer) As Integer
            Return CInt(Math.Round(value * DpiScale))
        End Function

        Public Shared Function DpiF(value As Single) As Single
            Return value * DpiScale
        End Function

        Public Shared Function Dpi(width As Integer, height As Integer) As Size
            Return New Size(Dpi(width), Dpi(height))
        End Function

        ''' <summary>Linear blend between two colors (hover and press transitions).</summary>
        Public Shared Function Blend(fromColor As Color, toColor As Color, t As Double) As Color
            t = Math.Max(0, Math.Min(1, t))
            Return Color.FromArgb(
                CInt(fromColor.A + (CInt(toColor.A) - fromColor.A) * t),
                CInt(fromColor.R + (CInt(toColor.R) - fromColor.R) * t),
                CInt(fromColor.G + (CInt(toColor.G) - fromColor.G) * t),
                CInt(fromColor.B + (CInt(toColor.B) - fromColor.B) * t))
        End Function

        ''' <summary>Ease-out cubic for slide and fade animations.</summary>
        Public Shared Function EaseOut(t As Double) As Double
            t = Math.Max(0, Math.Min(1, t))
            Return 1 - Math.Pow(1 - t, 3)
        End Function

    End Class

End Namespace
