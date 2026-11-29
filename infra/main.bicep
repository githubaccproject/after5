targetScope = 'resourceGroup'

@description('Deploy this first to an isolated development resource group.')
param location string = resourceGroup().location
param environment string = 'dev'
param prefix string = 'after5'
@secure()
param databasePassword string
@secure()
param jwtKey string
@secure()
param otpKey string
@secure()
param documentKey string
@secure()
param scanWebhookSecret string
@secure()
param smsAuthKey string
param smsTemplateId string
param smsOtpVariable string = 'VAR1'
param adminPhone string
param adminName string = 'After5 administrator'

var suffix = uniqueString(resourceGroup().id)
var appName = '${prefix}-${environment}-${suffix}'
var vaultName = 'kv-a5-${suffix}'
var storageName = 'sta5${suffix}'
var databaseName = 'after5'
var databaseUser = 'after5admin'

resource network 'Microsoft.Network/virtualNetworks@2024-05-01' = {
 name: '${prefix}-${environment}-vnet'
 location: location
 properties: {
  addressSpace: { addressPrefixes: ['10.45.0.0/16'] }
  subnets: [
   { name: 'app'
 properties: { addressPrefix: '10.45.1.0/24'
 delegations: [{ name: 'web'
 properties: { serviceName: 'Microsoft.Web/serverFarms' } }] } }
   { name: 'postgres'
 properties: { addressPrefix: '10.45.2.0/24'
 delegations: [{ name: 'postgres'
 properties: { serviceName: 'Microsoft.DBforPostgreSQL/flexibleServers' } }] } }
  ]
 }
}
resource dns 'Microsoft.Network/privateDnsZones@2024-06-01' = { name: '${prefix}.postgres.database.azure.com'
 location: 'global' }
resource dnsLink 'Microsoft.Network/privateDnsZones/virtualNetworkLinks@2024-06-01' = {
 parent: dns
 name: 'after5-network'
 location: 'global'
 properties: { registrationEnabled: false
 virtualNetwork: { id: network.id } }
}
resource postgres 'Microsoft.DBforPostgreSQL/flexibleServers@2024-08-01' = {
 name: 'pg-${appName}'
 location: location
 sku: { name: 'Standard_B1ms'
 tier: 'Burstable' }
 properties: {
  version: '16'
  administratorLogin: databaseUser
  administratorLoginPassword: databasePassword
  storage: { storageSizeGB: 32
 autoGrow: 'Enabled' }
  backup: { backupRetentionDays: 7
 geoRedundantBackup: 'Disabled' }
  highAvailability: { mode: 'Disabled' }
  network: { delegatedSubnetResourceId: '${network.id}/subnets/postgres'
 privateDnsZoneArmResourceId: dns.id
 publicNetworkAccess: 'Disabled' }
 }
 dependsOn: [dnsLink]
}
resource database 'Microsoft.DBforPostgreSQL/flexibleServers/databases@2024-08-01' = { parent: postgres
 name: databaseName
 properties: { charset: 'UTF8'
 collation: 'en_US.utf8' } }
resource storage 'Microsoft.Storage/storageAccounts@2023-05-01' = {
 name: storageName
 location: location
 sku: { name: 'Standard_LRS' }
 kind: 'StorageV2'
 properties: { minimumTlsVersion: 'TLS1_2'
 supportsHttpsTrafficOnly: true
 allowBlobPublicAccess: false
 allowSharedKeyAccess: false }
}
resource blobs 'Microsoft.Storage/storageAccounts/blobServices@2023-05-01' = {
 parent: storage
 name: 'default'
 properties: { deleteRetentionPolicy: { enabled: true
 days: 7 } }
}
resource documents 'Microsoft.Storage/storageAccounts/blobServices/containers@2023-05-01' = { parent: blobs
 name: 'tutor-documents'
 properties: { publicAccess: 'None' } }
resource topic 'Microsoft.EventGrid/topics@2022-06-15' = { name: '${prefix}-${environment}-scan-results'
 location: location }
resource defender 'Microsoft.Security/defenderForStorageSettings@2025-01-01' = {
 scope: storage
 name: 'current'
 properties: {
  isEnabled: true
  overrideSubscriptionLevelSettings: true
  malwareScanning: { onUpload: { isEnabled: true
 capGBPerMonth: 10 }
 scanResultsEventGridTopicResourceId: topic.id }
  sensitiveDataDiscovery: { isEnabled: false }
 }
}
resource bus 'Microsoft.ServiceBus/namespaces@2024-01-01' = { name: 'sb-${appName}'
 location: location
 sku: { name: 'Basic'
 tier: 'Basic' }
 properties: { minimumTlsVersion: '1.2'
 disableLocalAuth: true } }
resource queue 'Microsoft.ServiceBus/namespaces/queues@2024-01-01' = { parent: bus
 name: 'after5-events'
 properties: { maxDeliveryCount: 10
 defaultMessageTimeToLive: 'P7D'
 deadLetteringOnMessageExpiration: true } }
resource workspace 'Microsoft.OperationalInsights/workspaces@2023-09-01' = { name: 'logs-${appName}'
 location: location
 properties: { sku: { name: 'PerGB2018' }
 retentionInDays: 30
 workspaceCapping: { dailyQuotaGb: json('0.25') } } }
resource insights 'Microsoft.Insights/components@2020-02-02' = { name: 'appi-${appName}'
 location: location
 kind: 'web'
 properties: { Application_Type: 'web'
 WorkspaceResourceId: workspace.id
 IngestionMode: 'LogAnalytics' } }
resource vault 'Microsoft.KeyVault/vaults@2023-07-01' = { name: vaultName
 location: location
 properties: { tenantId: tenant().tenantId
 sku: { family: 'A'
 name: 'standard' }
 enableRbacAuthorization: true
 enableSoftDelete: true
 softDeleteRetentionInDays: 7
 enablePurgeProtection: true
 accessPolicies: [] } }
var values = {
 'database-connection': 'Host=${postgres.name}.postgres.database.azure.com;Database=${databaseName};Username=${databaseUser};Password=${databasePassword};SSL Mode=VerifyFull;Trust Server Certificate=false'
 'jwt-key': jwtKey
 'otp-key': otpKey
 'document-key': documentKey
 'scan-webhook-secret': scanWebhookSecret
 'sms-auth-key': smsAuthKey
}
resource secrets 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = [for secret in items(values): { parent: vault
 name: secret.key
 properties: { value: secret.value } }]
resource plan 'Microsoft.Web/serverfarms@2023-12-01' = { name: 'plan-${appName}'
 location: location
 kind: 'linux'
 sku: { name: 'B1'
 tier: 'Basic' }
 properties: { reserved: true } }
resource web 'Microsoft.Web/sites@2023-12-01' = {
 name: appName
 location: location
 kind: 'app,linux'
 identity: { type: 'SystemAssigned' }
 properties: {
  serverFarmId: plan.id
  httpsOnly: true
  virtualNetworkSubnetId: '${network.id}/subnets/app'
  siteConfig: { linuxFxVersion: 'DOTNETCORE|10.0'
 alwaysOn: true
 ftpsState: 'Disabled'
 minTlsVersion: '1.2'
 http20Enabled: true
 healthCheckPath: '/health/ready'
 appCommandLine: 'dotnet After5.Api.dll --migrate && dotnet After5.Api.dll' }
 }
}
resource vaultRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = { scope: vault
 name: guid(vault.id,web.id,'secrets-user')
 properties: { principalId: web.identity.principalId
 principalType: 'ServicePrincipal'
 roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions','4633458b-17de-408a-b874-0445c86b69e6') } }
resource blobRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = { scope: storage
 name: guid(storage.id,web.id,'blob-data')
 properties: { principalId: web.identity.principalId
 principalType: 'ServicePrincipal'
 roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions','ba92f5b4-2d11-453d-a403-e96b0029c9fe') } }
resource busRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = { scope: bus
 name: guid(bus.id,web.id,'sender')
 properties: { principalId: web.identity.principalId
 principalType: 'ServicePrincipal'
 roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions','69a216fc-b8fb-44d8-bc22-1f3c2cd27a39') } }
resource appsettings 'Microsoft.Web/sites/config@2023-12-01' = {
 parent: web
 name: 'appsettings'
 properties: {
  ASPNETCORE_ENVIRONMENT: 'Production'
  ASPNETCORE_FORWARDEDHEADERS_ENABLED: 'true'
  Database__Provider: 'Postgres'
  ConnectionStrings__Database: '@Microsoft.KeyVault(SecretUri=https://${vault.name}.vault.azure.net/secrets/database-connection/)'
  Jwt__Key: '@Microsoft.KeyVault(SecretUri=https://${vault.name}.vault.azure.net/secrets/jwt-key/)'
  Security__OtpKey: '@Microsoft.KeyVault(SecretUri=https://${vault.name}.vault.azure.net/secrets/otp-key/)'
  Security__DocumentKey: '@Microsoft.KeyVault(SecretUri=https://${vault.name}.vault.azure.net/secrets/document-key/)'
  Security__ScanWebhookSecret: '@Microsoft.KeyVault(SecretUri=https://${vault.name}.vault.azure.net/secrets/scan-webhook-secret/)'
  Sms__Provider: 'Msg91'
  Sms__AuthKey: '@Microsoft.KeyVault(SecretUri=https://${vault.name}.vault.azure.net/secrets/sms-auth-key/)'
  Sms__TemplateId: smsTemplateId
  Sms__OtpVariable: smsOtpVariable
  Bootstrap__AdminPhone: adminPhone
  Bootstrap__AdminName: adminName
  Storage__Endpoint: storage.properties.primaryEndpoints.blob
  Storage__Container: documents.name
  ServiceBus__Namespace: '${bus.name}.servicebus.windows.net'
  ServiceBus__Queue: queue.name
  AllowedOrigins__0: 'https://${web.properties.defaultHostName}'
  AllowedOrigins__1: 'https://localhost'
  APPLICATIONINSIGHTS_CONNECTION_STRING: insights.properties.ConnectionString
  APPLICATIONINSIGHTS_ENABLEADAPTIVESAMPLING: 'true'
  WEBSITE_RUN_FROM_PACKAGE: '1'
 }
 dependsOn: [secrets,vaultRole,blobRole,busRole,database]
}
output appName string = web.name
output appUrl string = 'https://${web.properties.defaultHostName}'
output vaultName string = vault.name
output scanTopicName string = topic.name
output databaseHost string = postgres.properties.fullyQualifiedDomainName
output serviceBusNamespace string = bus.name
