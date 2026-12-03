<#
.SYNOPSIS
  Loads fictional sample data into an EMPTY LenSync database so the screens can be reviewed with real-looking
  content: photographers, clients, and appointments from a few weeks back to a few weeks ahead of today.

.DESCRIPTION
  Demo/review use only; not part of the installer and never run by the app.

  It reads the studio's own packages, add-ons, hours, closed dates, slot step, buffer and reference prefix from
  the database, then builds bookings that follow the app's rules (PLAN.md §6.4, §14 Sprint 3):
    - inside opening hours, on the slot step, buffer between sessions, no overlaps among active sessions;
    - statuses that agree with "now" (server time): past = Completed or Cancelled, a session in progress =
      Checked-in, later today and ahead = Confirmed or Pending; a few reschedules linked both ways;
    - a status-log row for every change (remarks "Booked", "Rescheduled from …", "Moved to …", cancel reason);
    - prices and minutes snapshotted, codes <prefix>-<YYMM>-#### with ref_counters kept in step.
  One Saturday 1–2 weeks ahead is packed, so the availability calendar shows "Fully booked" / "Filling up".
  All names are invented; mobile numbers use the 555 block and emails the .example domain.

  The script refuses to run when the database already has clients or appointments. Credentials go in a
  temporary defaults file that is deleted afterwards (never on the command line).

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File tools\seed-sample-data.ps1
.EXAMPLE
  powershell -ExecutionPolicy Bypass -File tools\seed-sample-data.ps1 -User lensync_app -Password '...'
#>
param(
    [string]$MysqlBin = 'C:\xampp\mysql\bin',
    [string]$Server = 'localhost',
    [int]$Port = 3306,
    [string]$User = 'root',
    [string]$Password = '',
    [string]$Database = 'lensync_sms_db',
    [int]$DaysBack = 35,
    [int]$DaysAhead = 28,
    [int]$Seed = 2612
)

$ErrorActionPreference = 'Stop'
$inv = [Globalization.CultureInfo]::InvariantCulture
$mysql = Join-Path $MysqlBin 'mysql.exe'
if (-not (Test-Path $mysql)) { throw "mysql.exe was not found in '$MysqlBin'. Pass -MysqlBin <folder>." }

$utf8 = New-Object Text.UTF8Encoding($false)
$cnf = [IO.Path]::GetTempFileName()
$sqlFile = [IO.Path]::ChangeExtension([IO.Path]::GetTempFileName(), '.sql')
[IO.File]::WriteAllText($cnf, "[client]`r`nhost=$Server`r`nport=$Port`r`nuser=$User`r`npassword=`"$Password`"`r`ndefault-character-set=utf8mb4`r`n", $utf8)

function Invoke-Rows([string]$sql) {
    # Single-quoted SQL only: PowerShell 5.1 mangles double quotes passed to native programs.
    $out = & $mysql "--defaults-extra-file=$cnf" -N -B -D $Database -e $sql
    if ($LASTEXITCODE -ne 0) { throw "mysql.exe failed on: $sql" }
    # Always a list of rows (string[]), even for one row: @() would flatten a single row into its cells.
    $rows = New-Object Collections.Generic.List[object]
    foreach ($line in @($out)) { if ($line) { $rows.Add([string[]]($line -split "`t")) } }
    return , $rows
}
function Q($s) { if ($null -eq $s) { 'NULL' } else { "'" + ([string]$s).Replace('\', '\\').Replace("'", "''") + "'" } }
function T([datetime]$d) { "'" + $d.ToString('yyyy-MM-dd HH:mm:ss', $inv) + "'" }
function M([decimal]$m) { $m.ToString('0.00', $inv) }

try {
    # ------------------------------------------------------------------ guard and studio settings
    $counts = (Invoke-Rows 'SELECT (SELECT COUNT(*) FROM clients), (SELECT COUNT(*) FROM appointments)')[0]
    if ([int]$counts[0] -gt 0 -or [int]$counts[1] -gt 0) {
        throw "The database already has $($counts[0]) clients and $($counts[1]) appointments. Sample data loads only into an empty database."
    }
    $now = [datetime]::ParseExact((Invoke-Rows "SELECT DATE_FORMAT(NOW(), '%Y-%m-%d %H:%i:%s')")[0][0], 'yyyy-MM-dd HH:mm:ss', $inv)
    $today = $now.Date
    $studio = (Invoke-Rows 'SELECT ref_prefix, slot_step_min, buffer_min FROM studio_profile WHERE profile_id = 1')[0]
    $prefix = $studio[0]; $step = [int]$studio[1]; $buffer = [int]$studio[2]

    $hours = @{}
    foreach ($r in (Invoke-Rows 'SELECT weekday, IFNULL(opens_at, ''''), IFNULL(closes_at, ''''), is_closed FROM business_hours').ToArray()) {
        $hours[[int]$r[0]] = @{ Closed = ($r[3] -eq '1'); Opens = $(if ($r[1]) { [timespan]::Parse($r[1], $inv) }); Closes = $(if ($r[2]) { [timespan]::Parse($r[2], $inv) }) }
    }
    $closedDates = @{}
    foreach ($r in (Invoke-Rows "SELECT DATE_FORMAT(closed_date, '%Y-%m-%d') FROM closed_dates").ToArray()) { $closedDates[$r[0]] = $true }

    $packages = @((Invoke-Rows 'SELECT package_id, name, base_price, duration_min, pax_included, IFNULL(pax_max, pax_included) FROM packages WHERE is_active = 1 ORDER BY package_id').ToArray() | ForEach-Object {
            [pscustomobject]@{ Id = [int]$_[0]; Name = $_[1]; Price = [decimal]::Parse($_[2], $inv); Min = [int]$_[3]; PaxIn = [int]$_[4]; PaxMax = [int]$_[5] } })
    $addons = @((Invoke-Rows 'SELECT addon_id, name, price, extra_min FROM addons WHERE is_active = 1 ORDER BY addon_id').ToArray() | ForEach-Object {
            [pscustomobject]@{ Id = [int]$_[0]; Name = $_[1]; Price = [decimal]::Parse($_[2], $inv); Min = [int]$_[3] } })
    if ($packages.Count -eq 0) { throw 'No active packages. Run seed.sql (or add packages in Services) first.' }
    $users = @((Invoke-Rows 'SELECT user_id FROM users WHERE is_active = 1 ORDER BY user_id').ToArray() | ForEach-Object { [int]$_[0] })
    if ($users.Count -eq 0) { throw 'No active users. Finish the setup wizard first.' }

    $rng = New-Object System.Random $Seed
    function Pick($list) { $list[$rng.Next($list.Count)] }
    function Chance([double]$p) { $rng.NextDouble() -lt $p }

    $sql = New-Object Text.StringBuilder
    [void]$sql.AppendLine('SET NAMES utf8mb4;')
    [void]$sql.AppendLine('START TRANSACTION;')

    # ------------------------------------------------------------------ photographers (only when there are none)
    $photogIds = @((Invoke-Rows 'SELECT photographer_id FROM photographers WHERE is_active = 1').ToArray() | ForEach-Object { [int]$_[0] })
    if ($photogIds.Count -eq 0) {
        [void](Invoke-Rows "INSERT INTO photographers (full_name) VALUES ('Marco Dela Paz'), ('Jessa Villanueva'), ('Paolo Ramos'); SELECT 1")
        $photogIds = @((Invoke-Rows 'SELECT photographer_id FROM photographers WHERE is_active = 1').ToArray() | ForEach-Object { [int]$_[0] })
    }

    # ------------------------------------------------------------------ clients
    $names = @(
        'Andrea Mae Villanueva', 'Joshua Ramirez', 'Kristine Joy Dela Cruz', 'Mark Anthony Bautista', 'Princess Ann Agustin',
        'John Paul Domingo', "Ma. Cristina Pe$([char]0xF1)aranda", 'Carlo Miguel Aquino', 'Shiela Marie Tolentino', 'Rhea Mae Pascual',
        'Jericho Santos', 'Angelica Ramos', 'Kevin Lorenzo Cruz', 'Bea Patricia Garcia', 'Ryan Christopher Mendoza',
        'Jasmine Nicole Reyes', 'Paolo Gabriel Navarro', 'Trisha Mae Castillo', 'Leonard Dizon', 'Camille Joy Manalo',
        'Nathaniel Soriano', 'Hazel Ann Ocampo', 'Francis Jay Valdez', 'Kimberly Rose Salazar', 'Gerald Aguilar',
        'Mikaela Torres', 'Darwin Fernandez', 'Lovely Grace Mercado', 'Emmanuel Gonzales', 'Pauline Mae Rivera',
        'Janelle Sison', 'Ronald Pagulayan', 'Ella Marie Tumaneng', 'Jomar Guzman', 'Krizia Mae Baquiran',
        'Vincent Rafael Lim', 'Abigail Cabrera', 'Arnel Bulan', 'Nicole Anne Tamayo', 'Christian Dave Corpuz',
        'Sofia Isabel Medina', 'Jayson Labuguen', 'Maricel Agcaoili', 'Rodel Tuliao', 'Danica Rose Javier', 'Ivan Mallari')
    $clientNotes = @('Prefers weekend afternoons.', 'Regular client; likes the white backdrop.', 'Ask about the 1st-birthday theme next visit.',
        'Text only, please (no calls during work hours).', 'Usually books for the whole family.')
    $mobilePrefixes = @('0917', '0918', '0927', '0995', '0966', '0956')
    $clients = New-Object Collections.Generic.List[object]
    $clientIdBase = [int](Invoke-Rows 'SELECT IFNULL(MAX(client_id), 0) FROM clients')[0][0]
    [void]$sql.AppendLine('INSERT INTO clients (client_id, full_name, mobile_no, email, social_handle, notes, is_archived, created_by, created_at, updated_at) VALUES')
    $rows = @()
    for ($i = 0; $i -lt $names.Count; $i++) {
        $id = $clientIdBase + $i + 1
        $name = $names[$i]
        $mobile = $mobilePrefixes[$i % $mobilePrefixes.Count] + '555' + (100 + $i).ToString('0000', $inv)
        $parts = $name.ToLowerInvariant().Replace('ma. ', 'maria ').Replace([string][char]0xF1, 'n').Split(' ')
        $email = $(if (Chance 0.6) { "$($parts[0]).$($parts[$parts.Length - 1])@mail.example" })
        $social = $(if (Chance 0.5) { $name })
        $note = $(if (Chance 0.15) { Pick $clientNotes })
        $created = $today.AddDays( - ($DaysBack + $rng.Next(5, 90))).AddHours($rng.Next(9, 18)).AddMinutes($rng.Next(0, 60))
        $archived = $(if ($i -eq $names.Count - 1) { 1 } else { 0 })   # one archived client, to show the filter
        $rows += "($id, $(Q $name), $(Q $mobile), $(Q $email), $(Q $social), $(Q $note), $archived, $(Pick $users), $(T $created), $(T $created))"
        if ($archived -eq 0) { $clients.Add([pscustomobject]@{ Id = $id; Created = $created }) }
    }
    [void]$sql.AppendLine(($rows -join ",`r`n") + ';')

    # ------------------------------------------------------------------ the schedule, day by day
    $apptNotes = @('Bringing own props.', 'Graduation toga; needs a hanger.', 'Surprise for partner: text only, no calls.',
        'With a small dog.', 'Wheelchair user: keep the walkway clear.', 'Wants the pastel backdrop.', 'Matching shirts for the group.')
    $cancelPast = @('Did not arrive', 'Client asked to cancel', 'Bad weather', 'Client is sick')
    $cancelAhead = @('Client asked to cancel', 'Schedule conflict on client side')
    $appts = New-Object Collections.Generic.List[object]
    $nextId = [int](Invoke-Rows 'SELECT IFNULL(MAX(appointment_id), 0) FROM appointments')[0][0] + 1

    # The packed day: the first open Saturday 8–14 days ahead.
    $packed = $null
    for ($k = 8; $k -le 14; $k++) { $c = $today.AddDays($k); if ($c.DayOfWeek -eq 'Saturday') { $packed = $c; break } }

    function New-Session([datetime]$start, $pkg) {
        $extra = 0; $items = @()
        if ((Chance 0.15) -and ($addons | Where-Object { $_.Min -gt 0 })) {
            $a = Pick @($addons | Where-Object { $_.Min -gt 0 }); $items += [pscustomobject]@{ Addon = $a; Qty = 1 }; $extra += $a.Min
        }
        $pax = $pkg.PaxIn
        if ($pkg.PaxMax -gt $pkg.PaxIn -and (Chance 0.4)) { $pax = $rng.Next($pkg.PaxIn, $pkg.PaxMax + 1) }
        $paxAddon = $addons | Where-Object { $_.Name -like '*pax*' } | Select-Object -First 1
        if ($paxAddon -and (Chance 0.12)) { $q = $rng.Next(1, 3); $items += [pscustomobject]@{ Addon = $paxAddon; Qty = $q }; $pax += $q }
        $noTime = @($addons | Where-Object { $_.Min -eq 0 -and $_.Name -notlike '*pax*' })
        if ($noTime.Count -gt 0 -and (Chance 0.2)) { $items += [pscustomobject]@{ Addon = (Pick $noTime); Qty = $rng.Next(1, 4) } }
        $items = @($items | Group-Object { $_.Addon.Id } | ForEach-Object { $_.Group[0] })
        $total = $pkg.Price; foreach ($it in $items) { $total += $it.Addon.Price * $it.Qty }
        return [pscustomobject]@{
            Id = 0; Ref = ''; ClientId = 0; Pkg = $pkg; Pax = $pax; Start = $start; End = $start.AddMinutes($pkg.Min + $extra)
            Items = $items; Total = $total; Photog = $null; Notes = $(if (Chance 0.18) { Pick $apptNotes }); Status = 'PENDING'
            Cancel = $null; FromId = $null; Created = $start; By = (Pick $users); Log = (New-Object Collections.Generic.List[object])
        }
    }

    for ($off = - $DaysBack; $off -le $DaysAhead; $off++) {
        $d = $today.AddDays($off)
        $iso = [int]$d.DayOfWeek; if ($iso -eq 0) { $iso = 7 }
        $h = $hours[$iso]
        if ($null -eq $h -or $h.Closed -or $closedDates.ContainsKey($d.ToString('yyyy-MM-dd', $inv))) { continue }
        $weekend = $iso -ge 6
        $isPacked = $packed -and $d -eq $packed
        if ($isPacked) { $n = 999 }
        elseif ($off -lt 0) { $n = $(if ($weekend) { $rng.Next(8, 13) } else { $rng.Next(3, 8) }) }
        elseif ($off -eq 0) { $n = 9 }
        elseif ($off -le 7) { $n = $(if ($weekend) { $rng.Next(9, 14) } else { $rng.Next(3, 7) }) }
        elseif ($off -le 14) { $n = $(if ($weekend) { $rng.Next(5, 10) } else { $rng.Next(2, 5) }) }
        else { $n = $(if ($weekend) { $rng.Next(2, 6) } else { $rng.Next(0, 3) }) }
        if ($n -eq 0) { continue }

        $open = $d.Add($h.Opens); $close = $d.Add($h.Closes)
        $dayMin = ($close - $open).TotalMinutes
        # Spread the free time between sessions: an average gap that fills the day, varied at random.
        $avgGap = $(if ($isPacked) { 0 } else { [math]::Max(0, ($dayMin - $n * 25) / ($n + 1)) })
        $cursor = $open
        for ($s = 0; $s -lt $n; $s++) {
            $gap = $(if ($isPacked) { 0 } else { [math]::Round($avgGap * (0.3 + 1.4 * $rng.NextDouble())) })
            $start = $cursor.AddMinutes($gap)
            $fromMidnight = ($start - $d).TotalMinutes
            $start = $d.AddMinutes([math]::Ceiling($fromMidnight / $step) * $step)
            $pkg = Pick $packages
            $a = New-Session $start $pkg
            if ($a.End -gt $close) { break }
            $appts.Add($a)
            $cursor = $a.End.AddMinutes($buffer)
        }
    }

    # ------------------------------------------------------------------ statuses, history and who booked it
    $pendingNear = 0
    foreach ($a in $appts) {
        $a.ClientId = (Pick $clients).Id
        $client = $clients | Where-Object { $_.Id -eq $a.ClientId } | Select-Object -First 1
        $lead = $(if ($a.Start.Date -le $today.AddDays(-1)) { $rng.Next(1, 21) } else { $rng.Next(1, 14) })
        $created = $a.Start.Date.AddDays(-$lead).AddHours($rng.Next(9, 18)).AddMinutes($rng.Next(0, 12) * 5)
        if ($created -lt $client.Created) { $created = $client.Created.AddMinutes(5) }
        if ($created -gt $now.AddMinutes(-10)) { $created = $now.AddMinutes( - $rng.Next(10, 600)) }
        if ($created -gt $a.Start.AddMinutes(-15)) { $created = $a.Start.AddMinutes(-15) }
        $a.Created = $created
        $a.Log.Add(@($null, 'PENDING', 'Booked', $created, $a.By))

        $confirmAt = $created.AddHours($rng.Next(2, 30))
        $limit = $(if ($a.Start.AddMinutes(-30) -lt $now) { $a.Start.AddMinutes(-30) } else { $now })
        if ($confirmAt -gt $limit) { $confirmAt = $limit }
        if ($confirmAt -le $created) { $confirmAt = $created.AddMinutes(1) }
        $by = Pick $users

        if ($a.End -le $now) {
            # Done: mostly completed, some cancelled.
            if (Chance 0.12) {
                $reason = Pick $cancelPast
                $at = $(if ($reason -eq 'Did not arrive') { $a.Start.AddMinutes(30) } else { $a.Start.AddHours( - $rng.Next(2, 48)) })
                if ($at -gt $now) { $at = $now }
                if ($at -le $created) { $at = $created.AddMinutes(2) }
                $from = 'PENDING'
                if ($reason -eq 'Did not arrive' -or (Chance 0.5)) { $a.Log.Add(@('PENDING', 'CONFIRMED', $null, $confirmAt, $by)); $from = 'CONFIRMED'; if ($at -le $confirmAt) { $at = $confirmAt.AddMinutes(2) } }
                $a.Log.Add(@($from, 'CANCELLED', $reason, $at, (Pick $users)))
                $a.Status = 'CANCELLED'; $a.Cancel = $reason
            } else {
                $a.Log.Add(@('PENDING', 'CONFIRMED', $null, $confirmAt, $by))
                $in = $a.Start.AddMinutes( - $rng.Next(0, 3) * 5); if ($in -le $confirmAt) { $in = $confirmAt.AddMinutes(1) }
                $out = $a.End.AddMinutes($rng.Next(0, 3) * 5); if ($out -gt $now) { $out = $now }
                $a.Log.Add(@('CONFIRMED', 'CHECKED_IN', $null, $in, (Pick $users)))
                $a.Log.Add(@('CHECKED_IN', 'COMPLETED', $null, $out, (Pick $users)))
                $a.Status = 'COMPLETED'
            }
            $a.Photog = $(if ($a.Status -eq 'COMPLETED' -or (Chance 0.6)) { Pick $photogIds })
        } elseif ($a.Start -le $now) {
            # In progress right now.
            $a.Log.Add(@('PENDING', 'CONFIRMED', $null, $confirmAt, $by))
            $in = $a.Start.AddMinutes(-5); if ($in -le $confirmAt) { $in = $confirmAt.AddMinutes(1) }
            $a.Log.Add(@('CONFIRMED', 'CHECKED_IN', $null, $in, (Pick $users)))
            $a.Status = 'CHECKED_IN'; $a.Photog = Pick $photogIds
        } else {
            # Ahead: confirmed, still pending (today and tomorrow feed "Needs confirmation"), a few cancelled.
            $near = $a.Start.Date -le $today.AddDays(1)
            $pPending = $(if ($near) { 0.3 } else { 0.35 })
            if ((-not $near) -and (Chance 0.05)) {
                $reason = Pick $cancelAhead
                $at = $now.AddHours( - $rng.Next(1, 48)); if ($at -le $created) { $at = $created.AddMinutes(5) }
                $a.Log.Add(@('PENDING', 'CANCELLED', $reason, $at, $by)); $a.Status = 'CANCELLED'; $a.Cancel = $reason
            } elseif (Chance $pPending) {
                $a.Status = 'PENDING'; if ($near) { $pendingNear++ }
            } else {
                $a.Log.Add(@('PENDING', 'CONFIRMED', $null, $confirmAt, $by)); $a.Status = 'CONFIRMED'
            }
            $a.Photog = $(if ($a.Status -eq 'CONFIRMED' -and (Chance 0.8)) { Pick $photogIds })
        }
    }

    # A few reschedules: an older booking for the same client, moved to an upcoming one. Its old time no longer
    # blocks anything (Rescheduled rows don't count in the conflict check), so it can sit anywhere earlier.
    $moved = @($appts | Where-Object { $_.Start -gt $now.AddDays(1) -and $_.Status -in 'CONFIRMED', 'PENDING' } | Sort-Object { $rng.Next() } | Select-Object -First 5)
    foreach ($new in $moved) {
        $oldStart = $new.Start.AddDays( - $rng.Next(2, 9))
        if ($oldStart.DayOfWeek -eq 'Monday') { $oldStart = $oldStart.AddDays(-1) }
        $old = New-Session $oldStart $new.Pkg
        $old.ClientId = $new.ClientId
        $old.Created = $new.Created.AddDays( - $rng.Next(3, 10))
        $old.Log.Add(@($null, 'PENDING', 'Booked', $old.Created, $old.By))
        $old.Log.Add(@('PENDING', 'CONFIRMED', $null, $old.Created.AddHours(5), (Pick $users)))
        $old.Status = 'RESCHEDULED'
        $old.Notes = 'Client asked to move the session.'
        $appts.Add($old)
        $new.FromId = $old       # resolved to an id below
        $new.Log[0] = @($null, 'PENDING', '__RESCHEDULED_FROM__', $new.Created, $new.By)
    }

    # ------------------------------------------------------------------ ids and reference codes (issued in booking order)
    $ordered = @($appts | Sort-Object Created, Start)
    $counters = @{}
    foreach ($a in $ordered) {
        $a.Id = $nextId; $nextId++
        $yymm = $a.Start.ToString('yyMM', $inv)
        if (-not $counters.ContainsKey($yymm)) { $counters[$yymm] = [int]((Invoke-Rows "SELECT IFNULL(MAX(last_no), 0) FROM ref_counters WHERE yymm = '$yymm'")[0][0]) }
        $counters[$yymm]++
        $a.Ref = "$prefix-$yymm-$($counters[$yymm].ToString('0000', $inv))"
    }
    foreach ($new in $moved) {
        $old = $new.FromId
        $new.Log[0] = @($null, 'PENDING', "Rescheduled from $($old.Ref)", $new.Created, $new.By)
        $old.Log.Add(@('CONFIRMED', 'RESCHEDULED', "Moved to $($new.Ref)", $new.Created, $new.By))
    }

    # ------------------------------------------------------------------ SQL
    $cols = 'appointment_id, ref_code, client_id, package_id, photographer_id, pax_count, start_at, end_at, status, quoted_total, notes, cancel_reason, rescheduled_from_id, created_by, created_at, updated_at'
    $batch = @()
    foreach ($a in $ordered) {
        $fromId = $(if ($a.FromId) { $a.FromId.Id } else { 'NULL' })
        $updated = $a.Log | ForEach-Object { [datetime]$_[3] } | Sort-Object | Select-Object -Last 1
        $batch += "($($a.Id), $(Q $a.Ref), $($a.ClientId), $($a.Pkg.Id), $(if ($a.Photog) { $a.Photog } else { 'NULL' }), $($a.Pax), $(T $a.Start), $(T $a.End), '$($a.Status)', $(M $a.Total), $(Q $a.Notes), $(Q $a.Cancel), $fromId, $($a.By), $(T $a.Created), $(T $updated))"
    }
    # Rescheduled-from rows point backwards, and the old row is created first, so ordering by Created satisfies the FK.
    for ($i = 0; $i -lt $batch.Count; $i += 200) {
        [void]$sql.AppendLine("INSERT INTO appointments ($cols) VALUES")
        [void]$sql.AppendLine(($batch[$i..([math]::Min($i + 199, $batch.Count - 1))] -join ",`r`n") + ';')
    }
    $addRows = @(); $logRows = @()
    foreach ($a in $ordered) {
        foreach ($it in $a.Items) { $addRows += "($($a.Id), $($it.Addon.Id), $($it.Qty), $(M $it.Addon.Price), $($it.Addon.Min))" }
        foreach ($l in $a.Log) { $logRows += "($($a.Id), $(if ($l[0]) { "'$($l[0])'" } else { 'NULL' }), '$($l[1])', $(Q $l[2]), $($l[4]), $(T $l[3]))" }
    }
    if ($addRows.Count -gt 0) {
        [void]$sql.AppendLine('INSERT INTO appointment_addons (appointment_id, addon_id, qty, unit_price, extra_min) VALUES')
        [void]$sql.AppendLine(($addRows -join ",`r`n") + ';')
    }
    for ($i = 0; $i -lt $logRows.Count; $i += 400) {
        [void]$sql.AppendLine('INSERT INTO appointment_status_log (appointment_id, from_status, to_status, remark, changed_by, changed_at) VALUES')
        [void]$sql.AppendLine(($logRows[$i..([math]::Min($i + 399, $logRows.Count - 1))] -join ",`r`n") + ';')
    }
    foreach ($k in $counters.Keys) {
        [void]$sql.AppendLine("INSERT INTO ref_counters (yymm, last_no) VALUES ('$k', $($counters[$k])) ON DUPLICATE KEY UPDATE last_no = GREATEST(last_no, VALUES(last_no));")
    }
    [void]$sql.AppendLine('COMMIT;')
    [IO.File]::WriteAllText($sqlFile, $sql.ToString(), $utf8)

    & $mysql "--defaults-extra-file=$cnf" -D $Database -e "source $($sqlFile.Replace('\', '/'))"
    if ($LASTEXITCODE -ne 0) { throw 'Loading the sample data failed; nothing was saved (one transaction).' }

    $byStatus = ($ordered | Group-Object Status | Sort-Object Name | ForEach-Object { "$($_.Name.ToLowerInvariant()) $($_.Count)" }) -join ', '
    Write-Host "Loaded $($clients.Count + 1) clients (1 archived), $($photogIds.Count) photographers and $($ordered.Count) appointments ($byStatus)."
    Write-Host "Range $($today.AddDays(-$DaysBack).ToString('MMM d', $inv)) to $($today.AddDays($DaysAhead).ToString('MMM d, yyyy', $inv)); packed day: $(if ($packed) { $packed.ToString('ddd MMM d', $inv) } else { 'none' }); pending today/tomorrow: $pendingNear."
}
finally {
    Remove-Item -LiteralPath $cnf -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath $sqlFile -Force -ErrorAction SilentlyContinue
}
