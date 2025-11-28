# Azure Services Architecture Diagram

This diagram shows the architecture of the Expense Management System when deployed to Azure.

```
┌─────────────────────────────────────────────────────────────────────────────────────────┐
│                                    Azure Subscription                                     │
│                                                                                          │
│  ┌─────────────────────────────────────────────────────────────────────────────────────┐│
│  │                              Resource Group (rg-expensemgmt-demo)                    ││
│  │                                                                                      ││
│  │   ┌──────────────────────┐        ┌──────────────────────┐                         ││
│  │   │   User-Assigned      │        │    App Service       │                         ││
│  │   │   Managed Identity   │◄───────│    (ASP.NET 8.0)     │                         ││
│  │   │   (mid-expensemgmt)  │        │    Standard S1       │                         ││
│  │   └──────────┬───────────┘        └──────────┬───────────┘                         ││
│  │              │                               │                                      ││
│  │              │    Managed Identity Auth      │                                      ││
│  │              │                               │                                      ││
│  │              ▼                               │                                      ││
│  │   ┌──────────────────────┐                  │                                      ││
│  │   │    Azure SQL         │◄─────────────────┘                                      ││
│  │   │    Database          │    Connection String:                                    ││
│  │   │    (Northwind)       │    Active Directory Managed Identity                     ││
│  │   │    Basic Tier        │                                                          ││
│  │   │                      │                                                          ││
│  │   │  Entra ID Only Auth  │                                                          ││
│  │   └──────────────────────┘                                                          ││
│  │                                                                                      ││
│  │   ┌─────────────────────────────────────────────────────────────────────────────┐  ││
│  │   │                    Optional: GenAI Resources (deploy-with-chat.sh)          │  ││
│  │   │                                                                              │  ││
│  │   │   ┌────────────────────────┐         ┌────────────────────────┐            │  ││
│  │   │   │    Azure OpenAI        │         │    Azure AI Search     │            │  ││
│  │   │   │    (swedencentral)     │         │    (uksouth)           │            │  ││
│  │   │   │    GPT-4o Model        │◄────────│    Basic Tier          │            │  ││
│  │   │   │    S0 SKU              │         │                        │            │  ││
│  │   │   │                        │         │    RAG Context         │            │  ││
│  │   │   │    Function Calling    │         │    Storage             │            │  ││
│  │   │   └────────────────────────┘         └────────────────────────┘            │  ││
│  │   │                                                                              │  ││
│  │   └─────────────────────────────────────────────────────────────────────────────┘  ││
│  │                                                                                      ││
│  └─────────────────────────────────────────────────────────────────────────────────────┘│
│                                                                                          │
└─────────────────────────────────────────────────────────────────────────────────────────┘

                                    │
                                    │ HTTPS
                                    ▼
                          ┌─────────────────────┐
                          │       Users         │
                          │   (Web Browser)     │
                          └─────────────────────┘
```

## Data Flow

1. **User Request** → Users access the application via HTTPS through their web browser
2. **App Service** → Hosts the ASP.NET Core Razor Pages application with REST APIs
3. **Managed Identity** → Authenticates App Service to Azure SQL and Azure OpenAI
4. **Azure SQL** → Stores expense data with Entra ID-only authentication
5. **Azure OpenAI** (optional) → Provides natural language chat interface using GPT-4o
6. **AI Search** (optional) → Provides RAG capabilities for contextual responses

## Security Features

- **Azure AD-Only Authentication** on SQL Server (no SQL auth)
- **User-Assigned Managed Identity** for service-to-service auth
- **No API Keys** stored in code or configuration
- **HTTPS Only** for all connections
- **Minimum TLS 1.2** enforced

## Deployment Options

| Script | Resources Deployed |
|--------|-------------------|
| `deploy.sh` | App Service, SQL Database, Managed Identity |
| `deploy-with-chat.sh` | All above + Azure OpenAI, AI Search |
