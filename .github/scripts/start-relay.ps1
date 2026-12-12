# Starts the relay built in relay/target for the step that calls it, under the job's RELAY_KEYS_SECRET and with
# LIMITS_SCALE lifted for tests that register many devices from one address, then waits until it answers.
# Returns the relay's process; a process a step starts ends with the step.
if (-not $env:RELAY_KEYS_SECRET) { throw "the job draws RELAY_KEYS_SECRET before starting the relay" }
$env:PORT = "8758"; $env:MONGODB_URI = "mongodb://127.0.0.1:27017"; $env:MONGODB_DB = "buccanet_ci"
$env:PUBLIC_ORIGIN = "http://localhost:8759"; $env:MESSAGE_TTL_DAYS = "30"; $env:LIMITS_SCALE = "200"
$relay = Start-Process -FilePath relay/target/release/buccanet-relay.exe -PassThru -WindowStyle Hidden `
  -RedirectStandardOutput "$env:RUNNER_TEMP/relay.out.log" -RedirectStandardError "$env:RUNNER_TEMP/relay.err.log"
$ready = $false
foreach ($attempt in 1..30) {
  try {
    $ready = (Invoke-WebRequest -Uri "http://127.0.0.1:8758/healthz" -UseBasicParsing).Content -eq "ok"
  } catch {}
  if ($ready) { break }
  Start-Sleep -Seconds 1
}
if (-not $ready) { throw "the relay did not answer ok within 30 seconds" }
return $relay
