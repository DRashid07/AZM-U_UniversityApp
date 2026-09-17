targetScope = 'resourceGroup'

@description('Bütün resurs adları üçün əsas ad (yalnız kiçik hərf və rəqəm).')
@minLength(3)
@maxLength(16)
param baseName string = 'azmiu'

@description('Mühit profili: student (minReplicas=0, ucuz, cold-start) və ya stable (minReplicas=1).')
@allowed(['student', 'stable'])
param profile string = 'student'

param location string = resourceGroup().location

@description('Konteyner reyestri: ghcr (pulsuz) və ya acr (Basic, ~5 USD/ay).')
@allowed(['ghcr', 'acr'])
param registryMode string = 'ghcr'

@description('GHCR istifadəçi adı (GitHub hesabı, kiçik hərflə). registryMode=ghcr üçün vacibdir.')
param ghcrUsername string = ''

@description('API image: tam ad + immutable digest (məs. ghcr.io/user/azmiu-api@sha256:...).')
param apiImage string

@description('Web image: tam ad + immutable digest.')
param webImage string

param postgresAdminUser string = 'azmiu_admin'

@secure()
param postgresAdminPassword string

@description('PostgreSQL-i privat VNet + privat DNS ilə yerləşdir (tövsiyə olunur). Paylaşılan mühitdə avtomatik söndürülür.')
param usePrivateNetworking bool = true

@description('''
Mövcud Container Apps mühiti (ad + resurs qrupu). Azure for Students abunəliyində CƏMİ BİR mühit ola bilər
(MaxNumberOfGlobalEnvironmentsInSubExceeded), ona görə AZMİU Kursolog-un mühitini paylaşır. Boş olsa, öz mühiti yaradılır.
''')
param existingEnvironmentName string = ''
param existingEnvironmentResourceGroup string = ''

@description('Paylaşılan mühitdə baza public endpoint ilə işləyir — bu IP-lərə açıq olur (mühitin çıxış IP-si məlumdursa).')
param postgresAllowedIps array = []

@description('Azure daxilindən gələn trafikə icazə (0.0.0.0 qaydası) — paylaşılan mühit üçün lazımdır, bax modules/postgres.bicep.')
param postgresAllowAzureServices bool = false

@minValue(7)
@maxValue(35)
param postgresBackupRetentionDays int = 7

@description('Log Analytics günlük limit (GB) — xərc nəzarəti.')
param logDailyQuotaGb int = 1

param monthlyBudgetAmount int = 20
param budgetContactEmail string

@description('Custom domain (DNS + sertifikat hazır olandan sonra doldurulur).')
param webCustomDomain string = ''

@description('AZMİU-da brauzer API-yə birbaşa getmir (BFF) — API defolt olaraq yalnız mühitin daxilindən əlçatandır.')
param apiExternal bool = false

param smtpHost string
param smtpPort int = 587
param smtpUser string
param emailFrom string = 'no-reply@azmiu.edu.az'
param seedAdminEmail string

@description('false: yalnız infra (KV/DB/Storage) yaradılır — secret-lər yazılandan sonra true ilə təkrar işlədilir.')
param deployApps bool = true

// Region də suffiksə daxildir: quruluş başqa regiona köçəndə köhnə Key Vault-un (purge protection, 90 gün)
// silinmiş adı ilə toqquşmur. Abunəlikdə regiona bir Container Apps mühiti düşür — Kursolog swedencentral-dadır.
var suffix = uniqueString(resourceGroup().id, location)
var envName = '${baseName}-env'
var apiAppName = '${baseName}-api'
var webAppName = '${baseName}-web'
var migrateJobName = '${baseName}-migrate'
var storageName = toLower(replace('${baseName}st${suffix}', '-', ''))
var keyVaultName = '${baseName}-kv-${take(suffix, 6)}'
var postgresName = '${baseName}-pg-${take(suffix, 6)}'
var acrName = toLower(replace('${baseName}acr${take(suffix, 6)}', '-', ''))
var tags = {
  project: 'azmiu'
  profile: profile
  managedBy: 'bicep'
}

var minReplicas = profile == 'student' ? 0 : 1

// Paylaşılan mühit başqa VNet-dədir: öz şəbəkəmiz mənasız olur, baza public + firewall ilə işləyir.
var useExistingEnvironment = !empty(existingEnvironmentName)
var privateDatabase = usePrivateNetworking && !useExistingEnvironment

module network 'modules/network.bicep' = if (privateDatabase) {
  name: 'network'
  params: {
    baseName: baseName
    location: location
    tags: tags
  }
}

// Paylaşılan mühitdə loglar mühit sahibinin workspace-inə gedir — ayrıca Log Analytics yaradılmır.
module monitoring 'modules/monitoring.bicep' = if (!useExistingEnvironment) {
  name: 'monitoring'
  params: {
    baseName: baseName
    location: location
    tags: tags
    dailyQuotaGb: logDailyQuotaGb
  }
}

module identity 'modules/identity.bicep' = {
  name: 'identity'
  params: {
    baseName: baseName
    location: location
    tags: tags
  }
}

module acr 'modules/acr.bicep' = if (registryMode == 'acr') {
  name: 'acr'
  params: {
    acrName: acrName
    location: location
    tags: tags
    identityPrincipalId: identity.outputs.principalId
  }
}

module keyVault 'modules/keyvault.bicep' = {
  name: 'keyvault'
  params: {
    keyVaultName: keyVaultName
    location: location
    tags: tags
    identityPrincipalId: identity.outputs.principalId
  }
}

module postgres 'modules/postgres.bicep' = {
  name: 'postgres'
  params: {
    postgresName: postgresName
    location: location
    tags: tags
    adminUser: postgresAdminUser
    adminPassword: postgresAdminPassword
    backupRetentionDays: postgresBackupRetentionDays
    usePrivateNetworking: privateDatabase
    delegatedSubnetId: privateDatabase ? network!.outputs.postgresSubnetId : ''
    privateDnsZoneId: privateDatabase ? network!.outputs.postgresDnsZoneId : ''
    allowedIps: postgresAllowedIps
    allowAzureServices: postgresAllowAzureServices
  }
}

module containerEnv 'modules/containerapps-env.bicep' = if (!useExistingEnvironment) {
  name: 'containerapps-env'
  params: {
    envName: envName
    location: location
    tags: tags
    logAnalyticsCustomerId: monitoring!.outputs.workspaceCustomerId
    logAnalyticsSharedKey: monitoring!.outputs.workspaceSharedKey
    infrastructureSubnetId: privateDatabase ? network!.outputs.containerAppsSubnetId : ''
  }
}

resource sharedEnvironment 'Microsoft.App/managedEnvironments@2024-10-02-preview' existing = if (useExistingEnvironment) {
  name: empty(existingEnvironmentName) ? envName : existingEnvironmentName
  scope: resourceGroup(empty(existingEnvironmentResourceGroup) ? resourceGroup().name : existingEnvironmentResourceGroup)
}

var environmentId = useExistingEnvironment ? sharedEnvironment!.id : containerEnv!.outputs.environmentId
var environmentDomain = useExistingEnvironment ? sharedEnvironment!.properties.defaultDomain : containerEnv!.outputs.defaultDomain

module storage 'modules/storage.bicep' = {
  name: 'storage'
  params: {
    storageName: storageName
    location: location
    tags: tags
    identityPrincipalId: identity.outputs.principalId
  }
}

module apps 'modules/apps.bicep' = if (deployApps) {
  name: 'apps'
  params: {
    location: location
    tags: tags
    environmentId: environmentId
    environmentDefaultDomain: environmentDomain
    identityId: identity.outputs.identityId
    identityClientId: identity.outputs.clientId
    apiAppName: apiAppName
    webAppName: webAppName
    migrateJobName: migrateJobName
    apiImage: apiImage
    webImage: webImage
    apiExternal: apiExternal
    registryServer: registryMode == 'ghcr' ? 'ghcr.io' : '${acrName}.azurecr.io'
    registryUsername: registryMode == 'ghcr' ? ghcrUsername : ''
    keyVaultUri: keyVault.outputs.vaultUri
    dataProtectionKeyUri: keyVault.outputs.dataProtectionKeyUri
    storageBlobEndpoint: storage.outputs.blobEndpoint
    minReplicas: minReplicas
    webCustomDomain: webCustomDomain
    smtpHost: smtpHost
    smtpPort: smtpPort
    smtpUser: smtpUser
    emailFrom: emailFrom
    seedAdminEmail: seedAdminEmail
  }
}

module budget 'modules/budget.bicep' = {
  name: 'budget'
  params: {
    baseName: baseName
    amount: monthlyBudgetAmount
    contactEmail: budgetContactEmail
  }
}

output apiFqdn string = deployApps ? apps!.outputs.apiFqdn : ''
output webFqdn string = deployApps ? apps!.outputs.webFqdn : ''
output keyVaultName string = keyVaultName
output storageAccountName string = storageName
output postgresFqdn string = postgres.outputs.fqdn
output postgresServerName string = postgres.outputs.serverName
output identityClientId string = identity.outputs.clientId
output migrateJobName string = migrateJobName
