param([string]$ResourceGroup='rg-after5-dev',[string]$Location='centralindia',[Parameter(Mandatory=$true)][string]$AdminPhone,[Parameter(Mandatory=$true)][string]$SmsTemplateId)
$ErrorActionPreference='Stop'
function Run-Az { param([string[]]$Arguments) $value=& az @Arguments; if($LASTEXITCODE -ne 0){throw 'Azure command failed. Check the error above.'}; return $value }
function Random-Key { $bytes=New-Object byte[] 48; [Security.Cryptography.RandomNumberGenerator]::Fill($bytes); return [Convert]::ToBase64String($bytes) }
$root=Split-Path -Parent $PSScriptRoot
if(-not $env:AFTER5_SMS_AUTH_KEY){throw 'Set AFTER5_SMS_AUTH_KEY in your current shell; do not paste it into chat.'}
if($AdminPhone -notmatch '^\+91[6-9][0-9]{9}$'){throw 'AdminPhone must be a valid +91 mobile number.'}
Run-Az -Arguments @('account','show','--output','none')
$groupExists=Run-Az -Arguments @('group','exists','--name',$ResourceGroup,'--output','tsv')
if($groupExists -eq 'true'){
 $existing=Run-Az -Arguments @('resource','list','--resource-group',$ResourceGroup,'--resource-type','Microsoft.Web/sites','--query','length(@)','--output','tsv')
 if([int]$existing -gt 0){throw 'This resource group already contains an app. Use the code deployment workflow; do not rotate existing document encryption keys with initial provisioning.'}
}
Run-Az -Arguments @('group','create','--name',$ResourceGroup,'--location',$Location,'--output','none')
$scanKey=Random-Key
$keyBytes=New-Object byte[] 32; [Security.Cryptography.RandomNumberGenerator]::Fill($keyBytes)
$params=@{databasePassword=(Random-Key);jwtKey=(Random-Key);otpKey=(Random-Key);documentKey=[Convert]::ToBase64String($keyBytes);scanWebhookSecret=$scanKey;smsAuthKey=$env:AFTER5_SMS_AUTH_KEY;smsTemplateId=$SmsTemplateId;adminPhone=$AdminPhone}
$wrapped=@{};foreach($key in $params.Keys){$wrapped[$key]=@{value=$params[$key]}}
$parameterFile=Join-Path ([IO.Path]::GetTempPath()) ('after5-'+[guid]::NewGuid()+'.json')
try {
 @{parameters=$wrapped}|ConvertTo-Json -Depth 8|Set-Content -Path $parameterFile
 if(-not $IsWindows){& chmod 600 $parameterFile}
 $result=(Run-Az -Arguments @('deployment','group','create','--resource-group',$ResourceGroup,'--template-file',(Join-Path $root 'infra/main.bicep'),'--parameters',('@'+$parameterFile),'--query','properties.outputs','--output','json'))|ConvertFrom-Json
 $appName=$result.appName.value;$appUrl=$result.appUrl.value
 Push-Location $root
 try {
  $env:VITE_API_BASE_URL=$appUrl
  & npm ci;if($LASTEXITCODE -ne 0){throw 'npm ci failed'}
  & npm test;if($LASTEXITCODE -ne 0){throw 'Frontend tests failed'}
  & npm run build;if($LASTEXITCODE -ne 0){throw 'Frontend build failed'}
  & dotnet test After5.sln -c Release;if($LASTEXITCODE -ne 0){throw 'Backend tests failed'}
  New-Item backend/src/After5.Api/wwwroot -ItemType Directory -Force|Out-Null
  Copy-Item dist/* backend/src/After5.Api/wwwroot -Recurse -Force
  & dotnet publish backend/src/After5.Api -c Release -o artifacts/api;if($LASTEXITCODE -ne 0){throw 'API publish failed'}
  Compress-Archive -Path artifacts/api/* -DestinationPath artifacts/after5.zip -Force
  Run-Az -Arguments @('webapp','deploy','--resource-group',$ResourceGroup,'--name',$appName,'--src-path','artifacts/after5.zip','--type','zip','--output','none')
  $ready=$false;for($i=0;$i -lt 20;$i++){try{Invoke-WebRequest "$appUrl/health/ready"|Out-Null;$ready=$true;break}catch{Start-Sleep -Seconds 10}}
  if(-not $ready){throw 'App did not become ready. Inspect Azure App Service logs.'}
  @{parameters=@{topicName=@{value=$result.scanTopicName.value};appUrl=@{value=$appUrl};scanWebhookSecret=@{value=$scanKey}}}|ConvertTo-Json -Depth 8|Set-Content $parameterFile
  Run-Az -Arguments @('deployment','group','create','--resource-group',$ResourceGroup,'--template-file','infra/scan-subscription.bicep','--parameters',('@'+$parameterFile),'--output','none')
  Write-Host "After5 deployed: $appUrl"
  Write-Host "GitHub environment variables: AZURE_APP_NAME=$appName; AZURE_APP_URL=$appUrl. Configure OIDC before using the deployment workflow."
 } finally {Pop-Location;Remove-Item Env:VITE_API_BASE_URL -ErrorAction SilentlyContinue}
} finally {Remove-Item $parameterFile -Force -ErrorAction SilentlyContinue}
