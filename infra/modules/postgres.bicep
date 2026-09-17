param postgresName string
param location string
param tags object
param adminUser string
@secure()
param adminPassword string
param backupRetentionDays int
param usePrivateNetworking bool
param delegatedSubnetId string
param privateDnsZoneId string

@description('Public rejimdə girişə icazəli IP-lər (məs. paylaşılan Container Apps mühitinin çıxış IP-si). Boş olsa, heç kim qoşula bilmir.')
param allowedIps array = []

@description('''
Public rejimdə Azure daxilindən gələn trafikə icazə (0.0.0.0 qaydası). Container Apps mühitindən çıxan trafik
bazaya mühitin public IP-si kimi görünmür (Azure backbone), ona görə paylaşılan mühitdə bu tələb olunur.
Qoruma: təsadüfi güclü parol + TLS (Ssl Mode=Require); baza internetdən açıq deyil, yalnız Azure daxilindən.
''')
param allowAzureServices bool = false

resource server 'Microsoft.DBforPostgreSQL/flexibleServers@2024-08-01' = {
  name: postgresName
  location: location
  tags: tags
  sku: {
    name: 'Standard_B1ms'
    tier: 'Burstable'
  }
  properties: {
    version: '16'
    administratorLogin: adminUser
    administratorLoginPassword: adminPassword
    storage: {
      storageSizeGB: 32
      autoGrow: 'Disabled'
    }
    backup: {
      backupRetentionDays: backupRetentionDays
      geoRedundantBackup: 'Disabled'
    }
    highAvailability: {
      mode: 'Disabled'
    }
    network: usePrivateNetworking
      ? {
          delegatedSubnetResourceId: delegatedSubnetId
          privateDnsZoneArmResourceId: privateDnsZoneId
          publicNetworkAccess: 'Disabled'
        }
      : {
          publicNetworkAccess: 'Enabled'
        }
  }
}

resource database 'Microsoft.DBforPostgreSQL/flexibleServers/databases@2024-08-01' = {
  parent: server
  name: 'azmiu'
  properties: {
    charset: 'UTF8'
    collation: 'en_US.utf8'
  }
}

resource azureServicesRule 'Microsoft.DBforPostgreSQL/flexibleServers/firewallRules@2024-08-01' = if (!usePrivateNetworking && allowAzureServices) {
  parent: server
  name: 'AllowAllAzureServices'
  properties: {
    startIpAddress: '0.0.0.0'
    endIpAddress: '0.0.0.0'
  }
}

// Public rejimdə yalnız sadalanan IP-lər qoşula bilir (üstəlik parol + TLS: Ssl Mode=Require).
resource firewallRules 'Microsoft.DBforPostgreSQL/flexibleServers/firewallRules@2024-08-01' = [
  for (ip, index) in (usePrivateNetworking ? [] : allowedIps): {
    parent: server
    name: 'allow-${index}'
    properties: {
      startIpAddress: ip
      endIpAddress: ip
    }
  }
]

output fqdn string = server.properties.fullyQualifiedDomainName
output serverName string = postgresName
