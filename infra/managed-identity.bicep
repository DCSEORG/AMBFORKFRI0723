// User-Assigned Managed Identity for Expense Management System
// This identity is used for App Service to connect to Azure SQL and Azure OpenAI

@description('Location for the managed identity')
param location string

@description('Base name for the resource')
param baseName string

// Create User-Assigned Managed Identity
resource managedIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: 'mid-${baseName}'
  location: location
}

// Outputs
output managedIdentityId string = managedIdentity.id
output managedIdentityPrincipalId string = managedIdentity.properties.principalId
output managedIdentityClientId string = managedIdentity.properties.clientId
output managedIdentityName string = managedIdentity.name
