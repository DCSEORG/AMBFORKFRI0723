#!/bin/bash
# deploy.sh - Deployment script for Expense Management System
# Deploys App Service, Azure SQL Database, and configures the application
# Does NOT deploy GenAI resources - use deploy-with-chat.sh for that

set -e

# Configuration - Update these values before deployment
RESOURCE_GROUP="rg-expensemgmt-demo"
LOCATION="uksouth"
BASE_NAME="expensemgmt"

# Get current user info for SQL Admin
echo "Getting Azure AD user information..."
ADMIN_OBJECT_ID=$(az ad signed-in-user show --query id -o tsv)
ADMIN_LOGIN=$(az ad signed-in-user show --query userPrincipalName -o tsv)

echo "Admin Object ID: $ADMIN_OBJECT_ID"
echo "Admin Login: $ADMIN_LOGIN"

# Create resource group if it doesn't exist
echo "Creating resource group..."
az group create --name $RESOURCE_GROUP --location $LOCATION --output none

# Deploy infrastructure
echo "Deploying infrastructure (App Service, Managed Identity, Azure SQL)..."
DEPLOYMENT_OUTPUT=$(az deployment group create \
  --resource-group $RESOURCE_GROUP \
  --template-file infra/main.bicep \
  --parameters \
    location=$LOCATION \
    baseName=$BASE_NAME \
    deployGenAI=false \
    adminObjectId=$ADMIN_OBJECT_ID \
    adminLogin=$ADMIN_LOGIN \
  --query "properties.outputs" \
  --output json)

# Extract deployment outputs
APP_SERVICE_NAME=$(echo $DEPLOYMENT_OUTPUT | jq -r '.appServiceName.value')
APP_SERVICE_URL=$(echo $DEPLOYMENT_OUTPUT | jq -r '.appServiceUrl.value')
MANAGED_IDENTITY_CLIENT_ID=$(echo $DEPLOYMENT_OUTPUT | jq -r '.managedIdentityClientId.value')
MANAGED_IDENTITY_NAME=$(echo $DEPLOYMENT_OUTPUT | jq -r '.managedIdentityName.value')
SQL_SERVER_NAME=$(echo $DEPLOYMENT_OUTPUT | jq -r '.sqlServerName.value')
SQL_SERVER_FQDN=$(echo $DEPLOYMENT_OUTPUT | jq -r '.sqlServerFqdn.value')
DATABASE_NAME=$(echo $DEPLOYMENT_OUTPUT | jq -r '.databaseName.value')

echo ""
echo "Deployment outputs:"
echo "  App Service: $APP_SERVICE_NAME"
echo "  App URL: $APP_SERVICE_URL"
echo "  Managed Identity: $MANAGED_IDENTITY_NAME"
echo "  Managed Identity Client ID: $MANAGED_IDENTITY_CLIENT_ID"
echo "  SQL Server: $SQL_SERVER_NAME"
echo "  SQL Server FQDN: $SQL_SERVER_FQDN"
echo "  Database: $DATABASE_NAME"
echo ""

# Wait for SQL Server to be fully ready
echo "Waiting 30 seconds for SQL Server to be fully ready..."
sleep 30

# Add current IP to SQL firewall
echo "Adding current IP to SQL Server firewall..."
CURRENT_IP=$(curl -s https://api.ipify.org)
az sql server firewall-rule create \
  --resource-group $RESOURCE_GROUP \
  --server $SQL_SERVER_NAME \
  --name "AllowCurrentIP" \
  --start-ip-address $CURRENT_IP \
  --end-ip-address $CURRENT_IP \
  --output none

# Install required Python packages
echo "Installing Python dependencies..."
pip3 install --quiet pyodbc azure-identity

# Import database schema
echo "Importing database schema..."
# Update Python script with actual values
sed -i.bak "s/example.database.windows.net/$SQL_SERVER_FQDN/g" run-sql.py && rm -f run-sql.py.bak
sed -i.bak "s/database_name/$DATABASE_NAME/g" run-sql.py && rm -f run-sql.py.bak

python3 run-sql.py

# Configure database roles for managed identity
echo "Configuring database roles for managed identity..."
sed -i.bak "s/MANAGED-IDENTITY-NAME/$MANAGED_IDENTITY_NAME/g" script.sql && rm -f script.sql.bak
sed -i.bak "s/example.database.windows.net/$SQL_SERVER_FQDN/g" run-sql-dbrole.py && rm -f run-sql-dbrole.py.bak
sed -i.bak "s/database_name/$DATABASE_NAME/g" run-sql-dbrole.py && rm -f run-sql-dbrole.py.bak

python3 run-sql-dbrole.py

# Deploy stored procedures
echo "Deploying stored procedures..."
sed -i.bak "s/example.database.windows.net/$SQL_SERVER_FQDN/g" run-sql-stored-procs.py && rm -f run-sql-stored-procs.py.bak
sed -i.bak "s/database_name/$DATABASE_NAME/g" run-sql-stored-procs.py && rm -f run-sql-stored-procs.py.bak

python3 run-sql-stored-procs.py

# Configure App Service settings
echo "Configuring App Service settings..."
CONNECTION_STRING="Server=tcp:${SQL_SERVER_FQDN},1433;Database=${DATABASE_NAME};Authentication=Active Directory Managed Identity;User Id=${MANAGED_IDENTITY_CLIENT_ID};Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;"

az webapp config connection-string set \
  --resource-group $RESOURCE_GROUP \
  --name $APP_SERVICE_NAME \
  --settings DefaultConnection="$CONNECTION_STRING" \
  --connection-string-type SQLAzure \
  --output none

az webapp config appsettings set \
  --resource-group $RESOURCE_GROUP \
  --name $APP_SERVICE_NAME \
  --settings \
    "AZURE_CLIENT_ID=$MANAGED_IDENTITY_CLIENT_ID" \
    "ManagedIdentityClientId=$MANAGED_IDENTITY_CLIENT_ID" \
    "GenAI__Enabled=false" \
  --output none

# Deploy application code
echo "Deploying application code..."
az webapp deploy \
  --resource-group $RESOURCE_GROUP \
  --name $APP_SERVICE_NAME \
  --src-path ./app.zip

echo ""
echo "=========================================="
echo "Deployment complete!"
echo "=========================================="
echo ""
echo "App URL: $APP_SERVICE_URL/Index"
echo ""
echo "Note: Navigate to $APP_SERVICE_URL/Index to view the application"
echo "      (not just the root URL)"
echo ""
echo "The Chat UI is available but will show a message to deploy"
echo "GenAI resources using deploy-with-chat.sh for the full experience."
echo ""
