using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ExpenseManagement.Models;
using ExpenseManagement.Services;

namespace ExpenseManagement.Pages;

public class IndexModel : PageModel
{
    private readonly IExpenseService _expenseService;
    private readonly ILogger<IndexModel> _logger;

    public IndexModel(IExpenseService expenseService, ILogger<IndexModel> logger)
    {
        _expenseService = expenseService;
        _logger = logger;
    }

    public ExpenseStatistics Statistics { get; set; } = new();
    public List<Expense> RecentExpenses { get; set; } = new();

    public async Task OnGetAsync()
    {
        try
        {
            Statistics = await _expenseService.GetStatisticsAsync();
            RecentExpenses = await _expenseService.GetRecentExpensesAsync(10);
            
            if (_expenseService is ExpenseService service && !string.IsNullOrEmpty(service.LastError))
            {
                ViewData["ErrorMessage"] = service.LastError;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading dashboard");
            ViewData["ErrorMessage"] = $"Error loading dashboard: {ex.Message}";
        }
    }
}
