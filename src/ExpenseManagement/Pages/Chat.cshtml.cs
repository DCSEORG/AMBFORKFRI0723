using Microsoft.AspNetCore.Mvc.RazorPages;
using ExpenseManagement.Services;

namespace ExpenseManagement.Pages;

public class ChatModel : PageModel
{
    private readonly IChatService _chatService;
    private readonly ILogger<ChatModel> _logger;

    public ChatModel(IChatService chatService, ILogger<ChatModel> logger)
    {
        _chatService = chatService;
        _logger = logger;
    }

    public bool IsGenAIEnabled => _chatService.IsEnabled;

    public void OnGet()
    {
        _logger.LogInformation("Chat page loaded. GenAI enabled: {IsEnabled}", IsGenAIEnabled);
    }
}
