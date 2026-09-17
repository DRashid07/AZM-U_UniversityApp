param location string
param tags object
param environmentId string
param environmentDefaultDomain string
param identityId string
param identityClientId string
param apiAppName string
param webAppName string
param migrateJobName string
param apiImage string
param webImage string
param apiExternal bool
param registryServer string
param registryUsername string
param keyVaultUri string
param dataProtectionKeyUri string
param storageBlobEndpoint string
@minValue(0)
@maxValue(1)
param minReplicas int
@minValue(1)
@maxValue(1)
@description('Output cache, 2FA kodlarının təkrar yoxlaması və Web-in token keşi yaddaşdadır — hazırda bir replika.')
param maxReplicas int = 1
param webCustomDomain string
param smtpHost string
param smtpPort int
param smtpUser string
param emailFrom string
param seedAdminEmail string

var webFqdn = empty(webCustomDomain) ? '${webAppName}.${environmentDefaultDomain}' : webCustomDomain
var webBaseUrl = 'https://${webFqdn}'
// Daxili ingress: API yalnız eyni Container Apps mühitindən (Web-dən) əlçatandır.
var apiBaseUrl = apiExternal
  ? 'https://${apiAppName}.${environmentDefaultDomain}'
  : 'https://${apiAppName}.internal.${environmentDefaultDomain}'

var useGhcr = !empty(registryUsername)

var registries = [
  useGhcr
    ? {
        server: registryServer
        username: registryUsername
        passwordSecretRef: 'registry-password'
      }
    : {
        server: registryServer
        identity: identityId
      }
]

var registrySecrets = useGhcr
  ? [
      {
        name: 'registry-password'
        keyVaultUrl: '${keyVaultUri}secrets/GhcrPat'
        identity: identityId
      }
    ]
  : []

var dbSecret = {
  name: 'db-connection'
  keyVaultUrl: '${keyVaultUri}secrets/DbConnectionString'
  identity: identityId
}

var apiSecrets = [
  dbSecret
  {
    name: 'jwt-key'
    keyVaultUrl: '${keyVaultUri}secrets/JwtKey'
    identity: identityId
  }
  {
    name: 'smtp-password'
    keyVaultUrl: '${keyVaultUri}secrets/SmtpPassword'
    identity: identityId
  }
]

var apiEnv = [
  { name: 'ASPNETCORE_ENVIRONMENT', value: 'Production' }
  { name: 'AZURE_CLIENT_ID', value: identityClientId }
  { name: 'ConnectionStrings__DefaultConnection', secretRef: 'db-connection' }
  { name: 'Database__Provider', value: 'Postgres' }
  { name: 'Database__MigrateOnStartup', value: 'false' }
  { name: 'Jwt__Key', secretRef: 'jwt-key' }
  { name: 'Email__From', value: emailFrom }
  { name: 'Email__Smtp__Host', value: smtpHost }
  { name: 'Email__Smtp__Port', value: string(smtpPort) }
  { name: 'Email__Smtp__User', value: smtpUser }
  { name: 'Email__Smtp__Password', secretRef: 'smtp-password' }
  { name: 'Email__Smtp__EnableSsl', value: 'true' }
  { name: 'Web__BaseUrl', value: webBaseUrl }
  { name: 'DataProtection__BlobUri', value: '${storageBlobEndpoint}dataprotection/api-keys.xml' }
  { name: 'DataProtection__KeyVaultKeyUri', value: dataProtectionKeyUri }
  // Tələbə buludunun faylları: eyni storage hesabında «cloud» konteyneri, managed identity ilə.
  { name: 'Storage__Provider', value: 'AzureBlob' }
  { name: 'Storage__Blob__ServiceUri', value: storageBlobEndpoint }
  { name: 'Storage__Blob__Container', value: 'cloud' }
  { name: 'ForwardedHeaders__TrustAllProxies', value: 'true' }
  { name: 'Seed__DemoData', value: 'false' }
]

var webEnv = [
  { name: 'ASPNETCORE_ENVIRONMENT', value: 'Production' }
  { name: 'AZURE_CLIENT_ID', value: identityClientId }
  { name: 'ApiBaseUrl', value: apiBaseUrl }
  { name: 'ConnectionStrings__DefaultConnection', secretRef: 'db-connection' }
  { name: 'TokenStore__Provider', value: 'Postgres' }
  { name: 'DataProtection__BlobUri', value: '${storageBlobEndpoint}dataprotection/web-keys.xml' }
  { name: 'DataProtection__KeyVaultKeyUri', value: dataProtectionKeyUri }
  { name: 'ForwardedHeaders__TrustAllProxies', value: 'true' }
]

var probes = [
  {
    type: 'Startup'
    httpGet: {
      path: '/health/startup'
      port: 8080
    }
    initialDelaySeconds: 5
    periodSeconds: 5
    timeoutSeconds: 10
    failureThreshold: 30
  }
  {
    type: 'Liveness'
    httpGet: {
      path: '/health/live'
      port: 8080
    }
    periodSeconds: 30
    timeoutSeconds: 10
    failureThreshold: 5
  }
  {
    type: 'Readiness'
    httpGet: {
      path: '/health/ready'
      port: 8080
    }
    periodSeconds: 30
    timeoutSeconds: 10
    failureThreshold: 5
  }
]

resource apiApp 'Microsoft.App/containerApps@2024-10-02-preview' = {
  name: apiAppName
  location: location
  tags: tags
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: {
      '${identityId}': {}
    }
  }
  properties: {
    environmentId: environmentId
    workloadProfileName: 'Consumption'
    configuration: {
      activeRevisionsMode: 'Single'
      ingress: {
        external: apiExternal
        targetPort: 8080
        transport: 'auto'
        allowInsecure: false
      }
      registries: registries
      secrets: concat(apiSecrets, registrySecrets)
    }
    template: {
      containers: [
        {
          name: 'api'
          image: apiImage
          resources: {
            cpu: json('0.5')
            memory: '1Gi'
          }
          env: apiEnv
          probes: probes
        }
      ]
      scale: {
        minReplicas: minReplicas
        maxReplicas: maxReplicas
      }
    }
  }
}

resource webApp 'Microsoft.App/containerApps@2024-10-02-preview' = {
  name: webAppName
  location: location
  tags: tags
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: {
      '${identityId}': {}
    }
  }
  properties: {
    environmentId: environmentId
    workloadProfileName: 'Consumption'
    configuration: {
      activeRevisionsMode: 'Single'
      ingress: {
        external: true
        targetPort: 8080
        transport: 'auto'
        allowInsecure: false
        // Blazor Server: circuit bir replikaya bağlıdır.
        stickySessions: {
          affinity: 'sticky'
        }
      }
      registries: registries
      secrets: concat([dbSecret], registrySecrets)
    }
    template: {
      containers: [
        {
          name: 'web'
          image: webImage
          resources: {
            cpu: json('0.5')
            memory: '1Gi'
          }
          env: webEnv
          probes: probes
        }
      ]
      scale: {
        minReplicas: minReplicas
        maxReplicas: maxReplicas
      }
    }
  }
}

resource migrateJob 'Microsoft.App/jobs@2024-10-02-preview' = {
  name: migrateJobName
  location: location
  tags: tags
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: {
      '${identityId}': {}
    }
  }
  properties: {
    environmentId: environmentId
    workloadProfileName: 'Consumption'
    configuration: {
      triggerType: 'Manual'
      replicaTimeout: 900
      replicaRetryLimit: 0
      manualTriggerConfig: {
        parallelism: 1
        replicaCompletionCount: 1
      }
      registries: registries
      secrets: concat(
        apiSecrets,
        registrySecrets,
        [
          {
            name: 'seed-admin-password'
            keyVaultUrl: '${keyVaultUri}secrets/SeedAdminPassword'
            identity: identityId
          }
        ])
    }
    template: {
      containers: [
        {
          name: 'migrate'
          image: apiImage
          args: ['--migrate-only']
          resources: {
            cpu: json('0.5')
            memory: '1Gi'
          }
          env: concat(apiEnv, [
            { name: 'SeedAdmin__Email', value: seedAdminEmail }
            { name: 'SeedAdmin__Password', secretRef: 'seed-admin-password' }
          ])
        }
      ]
    }
  }
}

output apiFqdn string = apiApp.properties.configuration.ingress.fqdn
output webFqdn string = webApp.properties.configuration.ingress.fqdn
