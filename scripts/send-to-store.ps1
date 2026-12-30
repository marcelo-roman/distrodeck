# Sends a version to the Microsoft Store, as an update of the published app. Runs in the release workflow, with msstore in the PATH.
#
# The texts, the images and the price stay as they are in the Store. Only the package and what is new change.
# There is no password: GitHub signs a token for the job, and Microsoft Entra accepts it. It lasts minutes, so each command gets a new one.
param(
    [Parameter(Mandatory)][string]$Version,
    [Parameter(Mandatory)][string]$ProductId
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
[Console]::OutputEncoding = [Text.UTF8Encoding]::new() # the one msstore writes in
Set-Location "$PSScriptRoot/.."

$changelogs = @{ en = 'CHANGELOG.md'; pt = 'CHANGELOG.pt-BR.md' }

# The line below the title of the version.
function Read-News([string]$Changelog) {
    $text = (Get-Content $Changelog -Raw) -replace "`r"
    if ($text -notmatch "(?m)^## \[$([regex]::Escape($Version))\].*\n\n(?!#)(.+)$") { throw "$Changelog does not say what is new in $Version, in one line below its title" }
    $Matches[1]
}

function Invoke-Store {
    $token = Invoke-RestMethod "$env:ACTIONS_ID_TOKEN_REQUEST_URL&audience=api://AzureADTokenExchange" -Headers @{ Authorization = "Bearer $env:ACTIONS_ID_TOKEN_REQUEST_TOKEN" }
    $env:MSSTORE_CLIENT_ASSERTION = $token.value
    msstore @args
}

$news = @{}
foreach ($language in $changelogs.Keys) { $news[$language] = Read-News $changelogs[$language] }

Invoke-Store reconfigure --tenantId $env:STORE_TENANT_ID --sellerId $env:STORE_SELLER_ID --clientId $env:STORE_CLIENT_ID --clientAssertion
Invoke-Store settings --enableTelemetry false # it refuses any other command before the one above

# Starts a draft from the published version. A draft that was already there is deleted.
Invoke-Store publish "dist/Distrodeck-$Version-store.msixbundle" --appId $ProductId --noCommit

$submission = [Text.Json.Nodes.JsonNode]::Parse((Invoke-Store submission get $ProductId | Out-String))
foreach ($listing in $submission['Listings'].GetEnumerator()) {
    $language = $listing.Key.Split('-')[0] # the Store may add a country, as in en-us
    if (!$news.ContainsKey($language)) { throw "The Store has a page in $($listing.Key), and there is no changelog for it" }
    $listing.Value['BaseListing']['ReleaseNotes'] = [string]$news[$language]
}
$draft = New-TemporaryFile
Set-Content $draft $submission.ToJsonString()
Invoke-Store submission update $ProductId --payload $draft.FullName | Out-Null

Invoke-Store submission publish $ProductId
Invoke-Store submission poll $ProductId # fails when the Store refuses what was sent. The certification goes on after it
