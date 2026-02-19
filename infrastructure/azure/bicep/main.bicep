targetScope = 'resourceGroup'

@description('Azure region for deployment')
param location string = resourceGroup().location

@description('Container Apps environment name')
param environmentName string = 'tabms-env'

@description('Log Analytics workspace name')
param logAnalyticsWorkspaceName string = 'tabms-law'

@description('API container app name')
param apiAppName string = 'tabms-api'

@description('Frontend container app name')
param frontendAppName string = 'tabms-frontend'

@description('API container image reference')
param apiImage string

@description('Frontend container image reference')
param frontendImage string

@description('API container CPU')
param apiCpu string = '0.5'

@description('API container memory')
param apiMemory string = '1Gi'

@description('Frontend container CPU')
param frontendCpu string = '0.5'

@description('Frontend container memory')
param frontendMemory string = '1Gi'

module appEnv './modules/container-app-env.bicep' = {
  name: 'containerAppEnvironment'
  params: {
    location: location
    environmentName: environmentName
    logAnalyticsWorkspaceName: logAnalyticsWorkspaceName
  }
}

module apiApp './modules/container-app.bicep' = {
  name: 'apiContainerApp'
  params: {
    location: location
    appName: apiAppName
    environmentId: appEnv.outputs.environmentId
    image: apiImage
    targetPort: 8080
    cpu: apiCpu
    memory: apiMemory
    minReplicas: 1
    maxReplicas: 3
    envVars: [
      {
        name: 'ASPNETCORE_ENVIRONMENT'
        value: 'Production'
      }
    ]
  }
}

module frontendApp './modules/container-app.bicep' = {
  name: 'frontendContainerApp'
  params: {
    location: location
    appName: frontendAppName
    environmentId: appEnv.outputs.environmentId
    image: frontendImage
    targetPort: 80
    cpu: frontendCpu
    memory: frontendMemory
    minReplicas: 1
    maxReplicas: 2
    envVars: []
  }
}

output apiUrl string = apiApp.outputs.fqdn
output frontendUrl string = frontendApp.outputs.fqdn
