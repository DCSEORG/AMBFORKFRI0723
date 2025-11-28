using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ExpenseManagement.Models;
using ExpenseManagement.Services;

namespace ExpenseManagement.Pages;

public class ApprovalsModel : PageModel
{
    private readonly IExpenseService _expenseService;
    private readonly ILogger<ApprovalsModel> _logger;

    public ApprovalsModel(IExpenseService expenseService, ILogger<ApprovalsModel> logger)
    {
        _expenseService = expenseService;
        _logger = logger;
    }

    public List<Expense> PendingExpenses { get; set; } = new();
    public List<User> Managers { get; set; } = new();

    [BindProperty(SupportsGet = true)]
    public int? ReviewerId { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? SearchTerm { get; set; }

    public async Task OnGetAsync()
    {
        try
        {
            var users = await _expenseService.GetUsersAsync();
            Managers = users.Where(u => u.RoleName == "Manager").ToList();
            
            // Default to first manager if none selected
            if (!ReviewerId.HasValue && Managers.Any())
            {
                ReviewerId = Managers.First().UserId;
            }

            PendingExpenses = await _expenseService.GetPendingExpensesAsync();

            // Filter by search term if provided
            if (!string.IsNullOrWhiteSpace(SearchTerm))
            {
                PendingExpenses = PendingExpenses
                    .Where(e => e.Description?.Contains(SearchTerm, StringComparison.OrdinalIgnoreCase) == true ||
                               e.UserName?.Contains(SearchTerm, StringComparison.OrdinalIgnoreCase) == true ||
                               e.CategoryName?.Contains(SearchTerm, StringComparison.OrdinalIgnoreCase) == true)
                    .ToList();
            }

            if (_expenseService is ExpenseService service && !string.IsNullOrEmpty(service.LastError))
            {
                ViewData["ErrorMessage"] = service.LastError;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading approvals");
            ViewData["ErrorMessage"] = $"Error loading approvals: {ex.Message}";
        }
    }

    public async Task<IActionResult> OnPostApproveAsync(int id, int reviewerId)
    {
        try
        {
            await _expenseService.ApproveExpenseAsync(id, reviewerId);
            _logger.LogInformation("Expense {ExpenseId} approved by reviewer {ReviewerId}", id, reviewerId);
            return RedirectToPage(new { reviewerId });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error approving expense {ExpenseId}", id);
            ViewData["ErrorMessage"] = $"Error approving expense: {ex.Message}";
            ReviewerId = reviewerId;
            await OnGetAsync();
            return Page();
        }
    }

    public async Task<IActionResult> OnPostRejectAsync(int id, int reviewerId)
    {
        try
        {
            await _expenseService.RejectExpenseAsync(id, reviewerId);
            _logger.LogInformation("Expense {ExpenseId} rejected by reviewer {ReviewerId}", id, reviewerId);
            return RedirectToPage(new { reviewerId });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error rejecting expense {ExpenseId}", id);
            ViewData["ErrorMessage"] = $"Error rejecting expense: {ex.Message}";
            ReviewerId = reviewerId;
            await OnGetAsync();
            return Page();
        }
    }
}
