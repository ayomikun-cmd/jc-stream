# Run locally. Credentials are prompted privately and never saved to a file.
param([switch]$CheckOnly)
$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$videoId = '6Z8mljPt5C2rbxr5gWd2YlYUgI2p7M8wsBZDUUdpDwo'
$audioPlayback = 'nuWkdw9yA7Vv3HdMQmV4im1KmGkDPWJ8Am1WJ5o6qxU'
$headers = $null
$tokenId = $null
$tokenSecret = $null
$audio = $null
$parent = $null
$payload = $null
function Read-PrivateValue([string]$Label) {
 $secureValue = Read-Host $Label -AsSecureString
 try { return [Net.NetworkCredential]::new('', $secureValue).Password.Trim() }
 finally { $secureValue.Dispose() }
}
function Invoke-Mux([string]$Method, [string]$Path, $Body = $null) {
 $request = @{ Uri = "https://api.mux.com/video/v1/$Path"; Method = $Method; Headers = $headers; TimeoutSec = 30; MaximumRedirection = 0; ErrorAction = 'Stop' }
 if($null -ne $Body){ $request.ContentType='application/json'; $request.Body=($Body | ConvertTo-Json -Depth 8 -Compress) }
 try { return (Invoke-RestMethod @request).data }
 catch {
  $status = 'unavailable'
  if($_.Exception.Response){ $status = [int]$_.Exception.Response.StatusCode }
  # Do not print provider responses, which can contain credentials or stream keys.
  throw "Mux request failed (HTTP $status). Check Video Read/Write permissions and the selected environment. If this followed creation, rerun to check whether the connection was saved; do not create a second target manually."
 }
}
try {
 Write-Host 'JC Stream - connect video to the separate audio channel'
 Write-Host 'Use your Mux API Token ID and Token Secret, not an environment key or OBS stream key.'
 $tokenId = Read-PrivateValue 'Mux Token ID (hidden)'
 $tokenSecret = Read-PrivateValue 'Mux Token Secret (hidden)'
 if([string]::IsNullOrWhiteSpace($tokenId) -or [string]::IsNullOrWhiteSpace($tokenSecret)){ throw 'Both token fields are required.' }
 $headers = @{ Authorization = 'Basic ' + [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($tokenId + ':' + $tokenSecret)) }
 $lookup = Invoke-Mux 'GET' "playback-ids/$audioPlayback"
 if($lookup.object.type -ne 'live_stream'){ throw 'The supplied audio playback ID does not belong to a live channel.' }
 $audioId = [string]$lookup.object.id
 if($audioId -notmatch '^[a-zA-Z0-9]+$' -or $audioId -eq $videoId){ throw 'The audio destination is invalid or is the same as the video channel.' }
 $parent = Invoke-Mux 'GET' "live-streams/$videoId"
 $audio = Invoke-Mux 'GET' "live-streams/$audioId"
 if($parent.audio_only -eq $true){ throw 'The source channel is audio-only. No changes made.' }
 if($audio.audio_only -ne $true){ throw 'The destination is not configured as audio-only. No changes made.' }
 if([string]::IsNullOrWhiteSpace($audio.stream_key)){ throw 'Mux did not return an audio stream key. No changes made.' }
 # The destination must not forward anywhere, to prevent forwarding loops.
 if(@($audio.simulcast_targets | Where-Object { $null -ne $_ }).Count -gt 0){ throw 'The audio channel already has forwarding targets. Review these before connecting it.' }
 Write-Host "Video channel: $($parent.status). Audio channel: $($audio.status)."
 $existing = @($parent.simulcast_targets | Where-Object { $_.stream_key -eq $audio.stream_key -and $_.url -match '^rtmps?://(global-live|live)\.mux\.com(?::[0-9]+)?/app/?$' })
 if($existing.Count -gt 0){
  Write-Host "The forwarding connection already exists. Target status: $($existing[0].status)."
  Write-Host 'Keep the original VIDEO stream key in OBS. Start a short broadcast and test both website players.'
  return
 }
 if($CheckOnly){ Write-Host 'No forwarding connection exists. Run without -CheckOnly to set it up.'; return }
 if($parent.status -ne 'idle'){ throw 'Stop streaming in OBS, wait until the VIDEO channel is idle in Mux, then rerun.' }
 if($audio.status -ne 'idle'){ throw 'The audio channel is already receiving a broadcast. Stop that input first.' }
 Write-Host 'This will forward the video channel to your separate audio-only Mux channel.'
 Write-Host 'Mux-to-Mux forwarding is not yet verified for this account. Mux may reject it.'
 Write-Host 'Simulcasting and the second channel can incur additional usage charges while broadcasting.'
 if((Read-Host 'Type CONNECT to add this connection, or press Enter to cancel') -cne 'CONNECT'){ Write-Host 'Cancelled. No changes made.'; return }
 # Recheck the source immediately before writing, since the user may have started OBS.
 $parent = Invoke-Mux 'GET' "live-streams/$videoId"
 if($parent.status -ne 'idle'){ throw 'Video is no longer idle. Stop OBS and rerun.' }
 if(@($parent.simulcast_targets | Where-Object { $_.stream_key -eq $audio.stream_key }).Count -gt 0){ throw 'A target was added while this script was open. Rerun to check it.' }
 $payload = @{ url='rtmps://global-live.mux.com:443/app'; stream_key=$audio.stream_key; passthrough='JC Stream audio feed' }
 $created = Invoke-Mux 'POST' "live-streams/$videoId/simulcast-targets" $payload
 if([string]::IsNullOrWhiteSpace($created.id)){ throw 'No target ID returned. Rerun in check-only mode before retrying creation.' }
 Write-Host 'Mux accepted the forwarding configuration. Actual playback still needs testing.'
 Write-Host "Connection ID (not secret): $($created.id)"
 Write-Host 'Leave the original VIDEO stream key in OBS, then start a short broadcast.'
 Write-Host 'Check that both Mux channels become active, then test Watch Live and Listen Live.'
 Write-Host 'Website Listen Live: http://localhost:5042/Live/Listen'
 Write-Host 'If audio stays idle, stop the test broadcast and report the status. Do not post your keys.'
}
catch { Write-Host $_.Exception.Message -ForegroundColor Red; exit 1 }
finally {
 $headers=$null; $tokenId=$null; $tokenSecret=$null; $audio=$null; $parent=$null; $payload=$null
}
