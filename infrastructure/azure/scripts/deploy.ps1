param(
  [Parameter(Mandatory = $true)]
  [string]$ResourceGroup,

  [Parameter(Mandatory = $false)]
  [ValidateSet('staging', 'production')]
  [string]$Environment = 'staging'
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$parametersFile = Join-Path $PSScriptRoot "..\parameters\$Environment.parameters.json"
$templateFile = Join-Path $PSScriptRoot "..\bicep\main.bicep"

Write-Host "Running what-if for $Environment..."
az deployment group what-if \
  --resource-group $ResourceGroup \
  --template-file $templateFile \
  --parameters "@$parametersFile"

Write-Host "Deploying $Environment..."
az deployment group create \
  --resource-group $ResourceGroup \
  --template-file $templateFile \
  --parameters "@$parametersFile"
