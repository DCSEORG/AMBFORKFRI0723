using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ExpenseManagement.Models;
using ExpenseManagement.Services;
using System.ComponentModel.DataAnnotations;

namespace ExpenseManagement.Pages;

public class NewExpenseModel : PageModel
{
    private readonly IExpenseService _expenseService;
    private readonly ILogger<NewExpenseModel> _logger;

    public NewExpenseModel(IExpenseService expenseService, ILogger<NewExpenseModel> logger)
    {
        _expenseService = expenseService;
        _logger = logger;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public List<ExpenseCategory> Categories { get; set; } = new();
    public List<User> Users { get; set; } = new();

    public class InputModel
    {
        [Required(ErrorMessage = "Please select an employee")]
        [Display(Name = "Employee")]
        public int UserId { get; set; }

        [Required(ErrorMessage = "Please enter an amount")]
        [Range(0.01, 1000000, ErrorMessage = "Amount must be greater than £0.00")]
        [Display(Name = "Amount")]
        public decimal Amount { get; set; }

        [Required(ErrorMessage = "Please select a date")]
        [DataType(DataType.Date)]
        [Display(Name = "Date")]
        public DateTime ExpenseDate { get; set; } = DateTime.Today;

        [Required(ErrorMessage = "Please select a category")]
        [Display(Name = "Category")]
        public int CategoryId { get; set; }

        [StringLength(1000, ErrorMessage = "Description cannot exceed 1000 characters")]
        [Display(Name = "Description")]
        public string? Description { get; set; }
    }

    public async Task OnGetAsync()
    {
        await LoadDropdownsAsync();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        await LoadDropdownsAsync();

        if (!ModelState.IsValid)
        {
            return Page();
        }

        try
        {
            var request = new CreateExpenseRequest
            {
                UserId = Input.UserId,
                CategoryId = Input.CategoryId,
                Amount = Input.Amount,
                ExpenseDate = Input.ExpenseDate,
                Description = Input.Description
            };

            var expenseId = await _expenseService.CreateExpenseAsync(request);
            _logger.LogInformation("Created expense {ExpenseId}", expenseId);
            
            return RedirectToPage("/Expenses");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating expense");
            ViewData["ErrorMessage"] = $"Error creating expense: {ex.Message}";
            return Page();
        }
    }

    private async Task LoadDropdownsAsync()
    {
        try
        {
            Categories = await _expenseService.GetCategoriesAsync();
            Users = await _expenseService.GetUsersAsync();

            if (_expenseService is ExpenseService service && !string.IsNullOrEmpty(service.LastError))
            {
                ViewData["ErrorMessage"] = service.LastError;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading dropdowns");
            ViewData["ErrorMessage"] = $"Error loading form data: {ex.Message}";
        }
    }
}
