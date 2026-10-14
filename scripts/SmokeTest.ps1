param([string]$BaseUrl='http://localhost:5041',[Parameter(Mandatory=$true)][string]$Password)
$ErrorActionPreference='Stop'
$checks=0
function Check($Condition,$Message) {
 if(-not $Condition){throw "FAIL: $Message"}
 $script:checks++; Write-Output "PASS: $Message"
}
function Token($Html) {
 $match=[regex]::Match($Html,'name="__RequestVerificationToken"[^>]*value="([^"]+)"')
 if(-not $match.Success){throw 'Antiforgery token missing'}
 return [System.Net.WebUtility]::HtmlDecode($match.Groups[1].Value)
}
foreach($path in @('/','/Live/Watch','/Live/Listen','/Services')){
 $r=Invoke-WebRequest "$BaseUrl$path"
 Check ($r.StatusCode -eq 200) "Public page $path"
}
$login=Invoke-WebRequest "$BaseUrl/Admin/Services" -SessionVariable visitor
Check ($login.Content.Contains('Sign in to manage')) 'Admin requires sign in'
$r=Invoke-WebRequest "$BaseUrl/Admin/Account/Login" -Method Post -WebSession $visitor -Body @{
 Username='media-admin';Password=$Password;__RequestVerificationToken=(Token $login.Content)
}
Check ($r.Content.Contains('Manage services.')) 'Configured admin can sign in'
$create=Invoke-WebRequest "$BaseUrl/Admin/Services/Create" -WebSession $visitor
$title="Smoke test $([Guid]::NewGuid().ToString('N').Substring(0,8))"
$body=@{Title=$title;StartsAtUtc='2026-09-28T09:00';IsPublished='false';IsLive='false';__RequestVerificationToken=(Token $create.Content)}
$saved=Invoke-WebRequest "$BaseUrl/Admin/Services/Create" -Method Post -WebSession $visitor -Body $body
Check ($saved.Content.Contains($title)) 'Draft service persists'
$row=[regex]::Match($saved.Content,'(?s)<tr><td><strong>'+[regex]::Escape($title)+'.*?href="/Admin/Services/Edit/([0-9]+)"')
Check ($row.Success) 'Saved draft has edit link'
$id=$row.Groups[1].Value
$archive=Invoke-WebRequest "$BaseUrl/Services?q=$([uri]::EscapeDataString($title))"
Check (-not $archive.Content.Contains('<strong>'+$title)) 'Draft excluded from archive'
$draft=Invoke-WebRequest "$BaseUrl/Services/Details/$id" -SkipHttpErrorCheck
Check ($draft.StatusCode -eq 404) 'Draft detail is private'
$edit=Invoke-WebRequest "$BaseUrl/Admin/Services/Edit/$id" -WebSession $visitor
$version=[regex]::Match($edit.Content,'name="RowVersion"[^>]*value="([^"]*)"').Groups[1].Value
$body.RowVersion=[System.Net.WebUtility]::HtmlDecode($version)
$body.__RequestVerificationToken=Token $edit.Content
$body.IsPublished='true'
$published=Invoke-WebRequest "$BaseUrl/Admin/Services/Edit/$id" -Method Post -WebSession $visitor -Body $body
Check ($published.Content.Contains('Service saved.')) 'Edit publishes service'
$detail=Invoke-WebRequest "$BaseUrl/Services/Details/$id"
Check ($detail.Content.Contains($title)) 'Published service detail is public'
$edit=Invoke-WebRequest "$BaseUrl/Admin/Services/Edit/$id" -WebSession $visitor
$body.RowVersion=[System.Net.WebUtility]::HtmlDecode([regex]::Match($edit.Content,'name="RowVersion"[^>]*value="([^"]*)"').Groups[1].Value)
$body.__RequestVerificationToken=Token $edit.Content
$body.IsPublished='false'
$body.LiveVideoUrl='javascript:alert(1)'
$invalid=Invoke-WebRequest "$BaseUrl/Admin/Services/Edit/$id" -Method Post -WebSession $visitor -Body $body
Check ($invalid.Content.Contains('Enter a full HTTPS URL')) 'Unsafe media URL rejected'
$body.LiveVideoUrl=''
$null=Invoke-WebRequest "$BaseUrl/Admin/Services/Edit/$id" -Method Post -WebSession $visitor -Body $body
$private=Invoke-WebRequest "$BaseUrl/Services/Details/$id" -SkipHttpErrorCheck
Check ($private.StatusCode -eq 404) 'Unpublish returns service to draft'
$csrf=Invoke-WebRequest "$BaseUrl/Admin/Services/Create" -Method Post -WebSession $visitor -Body @{Title='Should never save'} -SkipHttpErrorCheck
Check ($csrf.StatusCode -eq 400) 'Mutation without antiforgery token rejected'
Write-Output "$checks checks passed. Test entry $id retained as a draft."
