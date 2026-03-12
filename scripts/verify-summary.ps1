$ErrorActionPreference='Stop'
$base='http://localhost:5000/api'
$loginBody=@{ email='admin@tabms.local'; password='Admin@12345'; tenantId='tenant-dev' } | ConvertTo-Json
$auth=Invoke-RestMethod -Uri "$base/auth/login" -Method Post -ContentType 'application/json' -Body $loginBody
$token=$auth.accessToken
$headers=@{ Authorization = "Bearer $token"; 'X-Tenant-Id'='tenant-dev' }

$tendersResp=Invoke-RestMethod -Uri "$base/tenders?pageNumber=1&pageSize=20" -Headers $headers -Method Get
$tender=$null
if ($tendersResp.data -and $tendersResp.data.Count -gt 0) { $tender=$tendersResp.data[0] }
if (-not $tender) {
  $newTender=@{ projectName='Verification Tender'; budget=1; industry='IT'; countryCode='SA'; description='Verification'; } | ConvertTo-Json
  $tender=Invoke-RestMethod -Uri "$base/tenders" -Headers $headers -Method Post -ContentType 'application/json' -Body $newTender
}
$tenderId=$tender.id

$docs=Invoke-RestMethod -Uri "$base/documents/tender/$tenderId" -Headers $headers -Method Get
$doc=$null
if ($docs -and $docs.Count -gt 0) { $doc=$docs[0] }
if (-not $doc) {
  $filePath=Join-Path (Get-Location) 'tmp-test.pdf'
  if (-not (Test-Path $filePath)) { throw 'tmp-test.pdf not found in workspace root' }
  $upload=Invoke-RestMethod -Uri "$base/documents/upload" -Headers $headers -Method Post -Form @{ tenderId = "$tenderId"; file = Get-Item $filePath; notes = 'verification upload' }
  $doc=$upload
}
$docId=$doc.id

$sum1=Invoke-RestMethod -Uri "$base/documents/$docId/summarize" -Headers $headers -Method Post
Start-Sleep -Milliseconds 500
$sum2=Invoke-RestMethod -Uri "$base/documents/$docId/summarize" -Headers $headers -Method Post
$summaryEndpoint=Invoke-RestMethod -Uri "$base/tenderanalysis/$tenderId/summary" -Headers $headers -Method Get
$timeline=Invoke-RestMethod -Uri "$base/timeline/tender/$tenderId" -Headers $headers -Method Get

$result=[ordered]@{
  tenderId=$tenderId
  documentId=$docId
  summarize1At=$sum1.summaryGeneratedAt
  summarize2At=$sum2.summaryGeneratedAt
  summaryEndpointAt=$summaryEndpoint.summaryGeneratedAt
  summaryLength=if ($summaryEndpoint.detailedSummary) { $summaryEndpoint.detailedSummary.Length } else { 0 }
  timelineCount=if ($timeline) { $timeline.Count } else { 0 }
}

$resultJson = $result | ConvertTo-Json -Depth 6
$resultJson
Set-Content -Path 'verification-summary-result.json' -Value $resultJson
