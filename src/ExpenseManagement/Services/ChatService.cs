using Azure;
using Azure.AI.OpenAI;
using Azure.Identity;
using OpenAI.Chat;
using System.Text.Json;

namespace ExpenseManagement.Services;

public interface IChatService
{
    Task<Models.ChatResponse> SendMessageAsync(Models.ChatRequest request);
    bool IsEnabled { get; }
}

public class ChatService : IChatService
{
    private readonly IExpenseService _expenseService;
    private readonly IConfiguration _configuration;
    private readonly ILogger<ChatService> _logger;
    private readonly bool _isEnabled;
    private readonly string? _endpoint;
    private readonly string? _deploymentName;

    public ChatService(IExpenseService expenseService, IConfiguration configuration, ILogger<ChatService> logger)
    {
        _expenseService = expenseService;
        _configuration = configuration;
        _logger = logger;
        _isEnabled = configuration.GetValue<bool>("GenAI:Enabled");
        _endpoint = configuration["OpenAI:Endpoint"];
        _deploymentName = configuration["OpenAI:DeploymentName"];
    }

    public bool IsEnabled => _isEnabled && !string.IsNullOrEmpty(_endpoint) && !string.IsNullOrEmpty(_deploymentName);

    public async Task<Models.ChatResponse> SendMessageAsync(Models.ChatRequest request)
    {
        if (!IsEnabled)
        {
            return new Models.ChatResponse
            {
                Message = "The GenAI chat feature is not enabled. To use this feature, deploy the application using deploy-with-chat.sh which sets up Azure OpenAI resources. " +
                         "Currently, the chat UI can display information but cannot use AI to understand natural language queries.",
                IsError = false
            };
        }

        try
        {
            // Use ManagedIdentityCredential with explicit client ID
            var managedIdentityClientId = _configuration["ManagedIdentityClientId"];
            Azure.Core.TokenCredential credential;
            
            if (!string.IsNullOrEmpty(managedIdentityClientId))
            {
                _logger.LogInformation("Using ManagedIdentityCredential with client ID: {ClientId}", managedIdentityClientId);
                credential = new ManagedIdentityCredential(managedIdentityClientId);
            }
            else
            {
                _logger.LogInformation("Using DefaultAzureCredential");
                credential = new DefaultAzureCredential();
            }

            var client = new AzureOpenAIClient(new Uri(_endpoint!), credential);
            var chatClient = client.GetChatClient(_deploymentName);

            // Define function tools for database operations
            var tools = GetFunctionTools();
            
            // Build conversation history
            var messages = new List<OpenAI.Chat.ChatMessage>
            {
                new SystemChatMessage(GetSystemPrompt())
            };

            if (request.History != null)
            {
                foreach (var msg in request.History)
                {
                    if (msg.Role == "user")
                        messages.Add(new UserChatMessage(msg.Content));
                    else if (msg.Role == "assistant")
                        messages.Add(new AssistantChatMessage(msg.Content));
                }
            }

            messages.Add(new UserChatMessage(request.Message));

            var options = new ChatCompletionOptions();
            foreach (var tool in tools)
            {
                options.Tools.Add(tool);
            }

            // Function calling loop
            var maxIterations = 5;
            var iteration = 0;

            while (iteration < maxIterations)
            {
                iteration++;
                var response = await chatClient.CompleteChatAsync(messages, options);
                var chatCompletion = response.Value;

                if (chatCompletion.FinishReason == ChatFinishReason.ToolCalls)
                {
                    // Process tool calls
                    var assistantMessage = new AssistantChatMessage(chatCompletion);
                    messages.Add(assistantMessage);

                    foreach (var toolCall in chatCompletion.ToolCalls)
                    {
                        var functionResult = await ExecuteFunctionAsync(toolCall.FunctionName, toolCall.FunctionArguments.ToString());
                        messages.Add(new ToolChatMessage(toolCall.Id, functionResult));
                    }
                }
                else
                {
                    // Return final response
                    var content = chatCompletion.Content.FirstOrDefault()?.Text ?? "I couldn't generate a response.";
                    return new Models.ChatResponse { Message = content, IsError = false };
                }
            }

            return new Models.ChatResponse
            {
                Message = "I apologize, but I couldn't complete your request after multiple attempts. Please try rephrasing your question.",
                IsError = false
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in chat service");
            return new Models.ChatResponse
            {
                Message = $"An error occurred while processing your request: {ex.Message}",
                IsError = true
            };
        }
    }

    private string GetSystemPrompt()
    {
        return @"You are an AI assistant for an Expense Management System. You help users manage their expenses by providing information and executing operations.

You have access to the following functions:
- get_expenses: Retrieves a list of expenses with optional filters (userId, statusId, categoryId, searchTerm)
- get_expense_by_id: Gets details of a specific expense
- get_categories: Gets all expense categories
- get_users: Gets all users
- get_statistics: Gets expense statistics (total count, pending approvals, approved amount)
- get_pending_expenses: Gets expenses waiting for approval
- create_expense: Creates a new expense
- submit_expense: Submits an expense for approval
- approve_expense: Approves an expense (manager action)
- reject_expense: Rejects an expense (manager action)

When listing expenses, format them nicely with:
- Date
- Category
- Amount in £ format
- Status
- Description

Use bullet points or numbered lists when appropriate. Be helpful and concise.";
    }

    private List<ChatTool> GetFunctionTools()
    {
        return new List<ChatTool>
        {
            ChatTool.CreateFunctionTool(
                "get_expenses",
                "Retrieves a list of expenses with optional filters",
                BinaryData.FromString(@"{
                    ""type"": ""object"",
                    ""properties"": {
                        ""userId"": { ""type"": ""integer"", ""description"": ""Filter by user ID"" },
                        ""statusId"": { ""type"": ""integer"", ""description"": ""Filter by status ID (1=Draft, 2=Submitted, 3=Approved, 4=Rejected)"" },
                        ""categoryId"": { ""type"": ""integer"", ""description"": ""Filter by category ID"" },
                        ""searchTerm"": { ""type"": ""string"", ""description"": ""Search term for description"" }
                    }
                }")),

            ChatTool.CreateFunctionTool(
                "get_expense_by_id",
                "Gets details of a specific expense",
                BinaryData.FromString(@"{
                    ""type"": ""object"",
                    ""properties"": {
                        ""expenseId"": { ""type"": ""integer"", ""description"": ""The expense ID"" }
                    },
                    ""required"": [""expenseId""]
                }")),

            ChatTool.CreateFunctionTool(
                "get_categories",
                "Gets all expense categories",
                BinaryData.FromString(@"{ ""type"": ""object"", ""properties"": {} }")),

            ChatTool.CreateFunctionTool(
                "get_users",
                "Gets all users in the system",
                BinaryData.FromString(@"{ ""type"": ""object"", ""properties"": {} }")),

            ChatTool.CreateFunctionTool(
                "get_statistics",
                "Gets expense statistics including total count, pending approvals, and approved amount",
                BinaryData.FromString(@"{
                    ""type"": ""object"",
                    ""properties"": {
                        ""userId"": { ""type"": ""integer"", ""description"": ""Optional user ID to filter statistics"" }
                    }
                }")),

            ChatTool.CreateFunctionTool(
                "get_pending_expenses",
                "Gets all expenses waiting for approval",
                BinaryData.FromString(@"{ ""type"": ""object"", ""properties"": {} }")),

            ChatTool.CreateFunctionTool(
                "create_expense",
                "Creates a new expense",
                BinaryData.FromString(@"{
                    ""type"": ""object"",
                    ""properties"": {
                        ""userId"": { ""type"": ""integer"", ""description"": ""User ID creating the expense"" },
                        ""categoryId"": { ""type"": ""integer"", ""description"": ""Category ID (1=Travel, 2=Meals, 3=Supplies, 4=Accommodation, 5=Other)"" },
                        ""amount"": { ""type"": ""number"", ""description"": ""Amount in GBP"" },
                        ""expenseDate"": { ""type"": ""string"", ""description"": ""Date of expense (YYYY-MM-DD)"" },
                        ""description"": { ""type"": ""string"", ""description"": ""Description of the expense"" }
                    },
                    ""required"": [""userId"", ""categoryId"", ""amount"", ""expenseDate""]
                }")),

            ChatTool.CreateFunctionTool(
                "submit_expense",
                "Submits an expense for approval",
                BinaryData.FromString(@"{
                    ""type"": ""object"",
                    ""properties"": {
                        ""expenseId"": { ""type"": ""integer"", ""description"": ""The expense ID to submit"" }
                    },
                    ""required"": [""expenseId""]
                }")),

            ChatTool.CreateFunctionTool(
                "approve_expense",
                "Approves an expense (manager action)",
                BinaryData.FromString(@"{
                    ""type"": ""object"",
                    ""properties"": {
                        ""expenseId"": { ""type"": ""integer"", ""description"": ""The expense ID to approve"" },
                        ""reviewerId"": { ""type"": ""integer"", ""description"": ""The manager's user ID"" }
                    },
                    ""required"": [""expenseId"", ""reviewerId""]
                }")),

            ChatTool.CreateFunctionTool(
                "reject_expense",
                "Rejects an expense (manager action)",
                BinaryData.FromString(@"{
                    ""type"": ""object"",
                    ""properties"": {
                        ""expenseId"": { ""type"": ""integer"", ""description"": ""The expense ID to reject"" },
                        ""reviewerId"": { ""type"": ""integer"", ""description"": ""The manager's user ID"" }
                    },
                    ""required"": [""expenseId"", ""reviewerId""]
                }"))
        };
    }

    private async Task<string> ExecuteFunctionAsync(string functionName, string arguments)
    {
        try
        {
            var args = JsonDocument.Parse(arguments);
            
            switch (functionName)
            {
                case "get_expenses":
                    int? userId = args.RootElement.TryGetProperty("userId", out var u) ? u.GetInt32() : null;
                    int? statusId = args.RootElement.TryGetProperty("statusId", out var s) ? s.GetInt32() : null;
                    int? categoryId = args.RootElement.TryGetProperty("categoryId", out var c) ? c.GetInt32() : null;
                    string? searchTerm = args.RootElement.TryGetProperty("searchTerm", out var st) ? st.GetString() : null;
                    var expenses = await _expenseService.GetExpensesAsync(userId, statusId, categoryId, searchTerm: searchTerm);
                    return JsonSerializer.Serialize(expenses.Select(e => new
                    {
                        e.ExpenseId,
                        e.UserName,
                        e.CategoryName,
                        Amount = $"£{e.AmountGBP:F2}",
                        Date = e.ExpenseDate.ToString("dd MMM yyyy"),
                        e.StatusName,
                        e.Description
                    }));

                case "get_expense_by_id":
                    var expenseId = args.RootElement.GetProperty("expenseId").GetInt32();
                    var expense = await _expenseService.GetExpenseByIdAsync(expenseId);
                    if (expense == null) return "Expense not found";
                    return JsonSerializer.Serialize(new
                    {
                        expense.ExpenseId,
                        expense.UserName,
                        expense.CategoryName,
                        Amount = $"£{expense.AmountGBP:F2}",
                        Date = expense.ExpenseDate.ToString("dd MMM yyyy"),
                        expense.StatusName,
                        expense.Description,
                        expense.ReviewerName,
                        ReviewedAt = expense.ReviewedAt?.ToString("dd MMM yyyy HH:mm")
                    });

                case "get_categories":
                    var categories = await _expenseService.GetCategoriesAsync();
                    return JsonSerializer.Serialize(categories);

                case "get_users":
                    var users = await _expenseService.GetUsersAsync();
                    return JsonSerializer.Serialize(users.Select(u => new { u.UserId, u.UserName, u.Email, u.RoleName }));

                case "get_statistics":
                    int? statsUserId = args.RootElement.TryGetProperty("userId", out var su) ? su.GetInt32() : null;
                    var stats = await _expenseService.GetStatisticsAsync(statsUserId);
                    return JsonSerializer.Serialize(new
                    {
                        stats.TotalExpenses,
                        stats.PendingApprovals,
                        ApprovedAmount = $"£{stats.ApprovedAmountGBP:F2}",
                        stats.ApprovedCount
                    });

                case "get_pending_expenses":
                    var pending = await _expenseService.GetPendingExpensesAsync();
                    return JsonSerializer.Serialize(pending.Select(e => new
                    {
                        e.ExpenseId,
                        e.UserName,
                        e.CategoryName,
                        Amount = $"£{e.AmountGBP:F2}",
                        Date = e.ExpenseDate.ToString("dd MMM yyyy"),
                        e.Description
                    }));

                case "create_expense":
                    var createRequest = new Models.CreateExpenseRequest
                    {
                        UserId = args.RootElement.GetProperty("userId").GetInt32(),
                        CategoryId = args.RootElement.GetProperty("categoryId").GetInt32(),
                        Amount = args.RootElement.GetProperty("amount").GetDecimal(),
                        ExpenseDate = DateTime.Parse(args.RootElement.GetProperty("expenseDate").GetString()!),
                        Description = args.RootElement.TryGetProperty("description", out var d) ? d.GetString() : null
                    };
                    var newId = await _expenseService.CreateExpenseAsync(createRequest);
                    return $"Successfully created expense with ID {newId}";

                case "submit_expense":
                    var submitId = args.RootElement.GetProperty("expenseId").GetInt32();
                    await _expenseService.SubmitExpenseAsync(submitId);
                    return $"Successfully submitted expense {submitId} for approval";

                case "approve_expense":
                    var approveId = args.RootElement.GetProperty("expenseId").GetInt32();
                    var approveReviewerId = args.RootElement.GetProperty("reviewerId").GetInt32();
                    await _expenseService.ApproveExpenseAsync(approveId, approveReviewerId);
                    return $"Successfully approved expense {approveId}";

                case "reject_expense":
                    var rejectId = args.RootElement.GetProperty("expenseId").GetInt32();
                    var rejectReviewerId = args.RootElement.GetProperty("reviewerId").GetInt32();
                    await _expenseService.RejectExpenseAsync(rejectId, rejectReviewerId);
                    return $"Successfully rejected expense {rejectId}";

                default:
                    return $"Unknown function: {functionName}";
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error executing function {FunctionName}", functionName);
            return $"Error executing {functionName}: {ex.Message}";
        }
    }
}
