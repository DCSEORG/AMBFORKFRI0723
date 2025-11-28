using Microsoft.Data.SqlClient;
using ExpenseManagement.Models;
using System.Data;

namespace ExpenseManagement.Services;

public interface IExpenseService
{
    Task<List<ExpenseCategory>> GetCategoriesAsync();
    Task<List<ExpenseStatus>> GetStatusesAsync();
    Task<List<User>> GetUsersAsync();
    Task<User?> GetUserByIdAsync(int userId);
    Task<List<Expense>> GetExpensesAsync(int? userId = null, int? statusId = null, int? categoryId = null, 
        DateTime? fromDate = null, DateTime? toDate = null, string? searchTerm = null);
    Task<Expense?> GetExpenseByIdAsync(int expenseId);
    Task<List<Expense>> GetPendingExpensesAsync(int? managerId = null);
    Task<int> CreateExpenseAsync(CreateExpenseRequest request);
    Task UpdateExpenseAsync(UpdateExpenseRequest request);
    Task SubmitExpenseAsync(int expenseId);
    Task ApproveExpenseAsync(int expenseId, int reviewerId);
    Task RejectExpenseAsync(int expenseId, int reviewerId);
    Task DeleteExpenseAsync(int expenseId);
    Task<ExpenseStatistics> GetStatisticsAsync(int? userId = null);
    Task<List<Expense>> GetRecentExpensesAsync(int topN = 10);
}

public class ExpenseService : IExpenseService
{
    private readonly string _connectionString;
    private readonly ILogger<ExpenseService> _logger;
    private readonly bool _useDummyData;
    private string? _lastError;

    public ExpenseService(IConfiguration configuration, ILogger<ExpenseService> logger)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection") ?? string.Empty;
        _logger = logger;
        _useDummyData = string.IsNullOrEmpty(_connectionString);
    }

    public string? LastError => _lastError;

    private async Task<SqlConnection> GetConnectionAsync()
    {
        var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        return connection;
    }

    public async Task<List<ExpenseCategory>> GetCategoriesAsync()
    {
        if (_useDummyData) return GetDummyCategories();

        try
        {
            var categories = new List<ExpenseCategory>();
            await using var connection = await GetConnectionAsync();
            await using var command = new SqlCommand("sp_GetExpenseCategories", connection)
            {
                CommandType = CommandType.StoredProcedure
            };

            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                categories.Add(new ExpenseCategory
                {
                    CategoryId = reader.GetInt32(reader.GetOrdinal("CategoryId")),
                    CategoryName = reader.GetString(reader.GetOrdinal("CategoryName")),
                    IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive"))
                });
            }
            return categories;
        }
        catch (Exception ex)
        {
            _lastError = $"Error getting categories: {ex.Message} (File: ExpenseService.cs, Method: GetCategoriesAsync)";
            _logger.LogError(ex, "Error getting categories");
            return GetDummyCategories();
        }
    }

    public async Task<List<ExpenseStatus>> GetStatusesAsync()
    {
        if (_useDummyData) return GetDummyStatuses();

        try
        {
            var statuses = new List<ExpenseStatus>();
            await using var connection = await GetConnectionAsync();
            await using var command = new SqlCommand("sp_GetExpenseStatuses", connection)
            {
                CommandType = CommandType.StoredProcedure
            };

            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                statuses.Add(new ExpenseStatus
                {
                    StatusId = reader.GetInt32(reader.GetOrdinal("StatusId")),
                    StatusName = reader.GetString(reader.GetOrdinal("StatusName"))
                });
            }
            return statuses;
        }
        catch (Exception ex)
        {
            _lastError = $"Error getting statuses: {ex.Message} (File: ExpenseService.cs, Method: GetStatusesAsync)";
            _logger.LogError(ex, "Error getting statuses");
            return GetDummyStatuses();
        }
    }

    public async Task<List<User>> GetUsersAsync()
    {
        if (_useDummyData) return GetDummyUsers();

        try
        {
            var users = new List<User>();
            await using var connection = await GetConnectionAsync();
            await using var command = new SqlCommand("sp_GetUsers", connection)
            {
                CommandType = CommandType.StoredProcedure
            };

            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                users.Add(new User
                {
                    UserId = reader.GetInt32(reader.GetOrdinal("UserId")),
                    UserName = reader.GetString(reader.GetOrdinal("UserName")),
                    Email = reader.GetString(reader.GetOrdinal("Email")),
                    RoleId = reader.GetInt32(reader.GetOrdinal("RoleId")),
                    RoleName = reader.GetString(reader.GetOrdinal("RoleName")),
                    ManagerId = reader.IsDBNull(reader.GetOrdinal("ManagerId")) ? null : reader.GetInt32(reader.GetOrdinal("ManagerId")),
                    IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive"))
                });
            }
            return users;
        }
        catch (Exception ex)
        {
            _lastError = $"Error getting users: {ex.Message} (File: ExpenseService.cs, Method: GetUsersAsync)";
            _logger.LogError(ex, "Error getting users");
            return GetDummyUsers();
        }
    }

    public async Task<User?> GetUserByIdAsync(int userId)
    {
        if (_useDummyData) return GetDummyUsers().FirstOrDefault(u => u.UserId == userId);

        try
        {
            await using var connection = await GetConnectionAsync();
            await using var command = new SqlCommand("sp_GetUserById", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.AddWithValue("@UserId", userId);

            await using var reader = await command.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return new User
                {
                    UserId = reader.GetInt32(reader.GetOrdinal("UserId")),
                    UserName = reader.GetString(reader.GetOrdinal("UserName")),
                    Email = reader.GetString(reader.GetOrdinal("Email")),
                    RoleId = reader.GetInt32(reader.GetOrdinal("RoleId")),
                    RoleName = reader.GetString(reader.GetOrdinal("RoleName")),
                    ManagerId = reader.IsDBNull(reader.GetOrdinal("ManagerId")) ? null : reader.GetInt32(reader.GetOrdinal("ManagerId")),
                    IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive"))
                };
            }
            return null;
        }
        catch (Exception ex)
        {
            _lastError = $"Error getting user: {ex.Message} (File: ExpenseService.cs, Method: GetUserByIdAsync)";
            _logger.LogError(ex, "Error getting user by ID {UserId}", userId);
            return GetDummyUsers().FirstOrDefault(u => u.UserId == userId);
        }
    }

    public async Task<List<Expense>> GetExpensesAsync(int? userId = null, int? statusId = null, int? categoryId = null,
        DateTime? fromDate = null, DateTime? toDate = null, string? searchTerm = null)
    {
        if (_useDummyData) return GetDummyExpenses();

        try
        {
            var expenses = new List<Expense>();
            await using var connection = await GetConnectionAsync();
            await using var command = new SqlCommand("sp_GetExpenses", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);
            command.Parameters.AddWithValue("@StatusId", (object?)statusId ?? DBNull.Value);
            command.Parameters.AddWithValue("@CategoryId", (object?)categoryId ?? DBNull.Value);
            command.Parameters.AddWithValue("@FromDate", (object?)fromDate ?? DBNull.Value);
            command.Parameters.AddWithValue("@ToDate", (object?)toDate ?? DBNull.Value);
            command.Parameters.AddWithValue("@SearchTerm", (object?)searchTerm ?? DBNull.Value);

            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                expenses.Add(MapExpenseFromReader(reader));
            }
            return expenses;
        }
        catch (Exception ex)
        {
            _lastError = $"Error getting expenses: {ex.Message} (File: ExpenseService.cs, Method: GetExpensesAsync). " +
                        $"If this is a managed identity issue, ensure the managed identity has db_datareader and db_datawriter roles on the database.";
            _logger.LogError(ex, "Error getting expenses");
            return GetDummyExpenses();
        }
    }

    public async Task<Expense?> GetExpenseByIdAsync(int expenseId)
    {
        if (_useDummyData) return GetDummyExpenses().FirstOrDefault(e => e.ExpenseId == expenseId);

        try
        {
            await using var connection = await GetConnectionAsync();
            await using var command = new SqlCommand("sp_GetExpenseById", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.AddWithValue("@ExpenseId", expenseId);

            await using var reader = await command.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return MapExpenseFromReader(reader);
            }
            return null;
        }
        catch (Exception ex)
        {
            _lastError = $"Error getting expense: {ex.Message} (File: ExpenseService.cs, Method: GetExpenseByIdAsync)";
            _logger.LogError(ex, "Error getting expense by ID {ExpenseId}", expenseId);
            return GetDummyExpenses().FirstOrDefault(e => e.ExpenseId == expenseId);
        }
    }

    public async Task<List<Expense>> GetPendingExpensesAsync(int? managerId = null)
    {
        if (_useDummyData) return GetDummyExpenses().Where(e => e.StatusName == "Submitted").ToList();

        try
        {
            var expenses = new List<Expense>();
            await using var connection = await GetConnectionAsync();
            await using var command = new SqlCommand("sp_GetPendingExpenses", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.AddWithValue("@ManagerId", (object?)managerId ?? DBNull.Value);

            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                expenses.Add(MapExpenseFromReader(reader, includeReviewer: false));
            }
            return expenses;
        }
        catch (Exception ex)
        {
            _lastError = $"Error getting pending expenses: {ex.Message} (File: ExpenseService.cs, Method: GetPendingExpensesAsync)";
            _logger.LogError(ex, "Error getting pending expenses");
            return GetDummyExpenses().Where(e => e.StatusName == "Submitted").ToList();
        }
    }

    public async Task<int> CreateExpenseAsync(CreateExpenseRequest request)
    {
        if (_useDummyData)
        {
            _lastError = "Cannot create expense: Database connection not configured. Using dummy data mode.";
            throw new InvalidOperationException(_lastError);
        }

        try
        {
            await using var connection = await GetConnectionAsync();
            await using var command = new SqlCommand("sp_CreateExpense", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.AddWithValue("@UserId", request.UserId);
            command.Parameters.AddWithValue("@CategoryId", request.CategoryId);
            command.Parameters.AddWithValue("@AmountMinor", (int)(request.Amount * 100));
            command.Parameters.AddWithValue("@ExpenseDate", request.ExpenseDate);
            command.Parameters.AddWithValue("@Description", (object?)request.Description ?? DBNull.Value);
            command.Parameters.AddWithValue("@ReceiptFile", (object?)request.ReceiptFile ?? DBNull.Value);
            
            var outputParam = new SqlParameter("@ExpenseId", SqlDbType.Int) { Direction = ParameterDirection.Output };
            command.Parameters.Add(outputParam);

            await command.ExecuteNonQueryAsync();
            return (int)outputParam.Value;
        }
        catch (Exception ex)
        {
            _lastError = $"Error creating expense: {ex.Message} (File: ExpenseService.cs, Method: CreateExpenseAsync)";
            _logger.LogError(ex, "Error creating expense");
            throw;
        }
    }

    public async Task UpdateExpenseAsync(UpdateExpenseRequest request)
    {
        if (_useDummyData)
        {
            _lastError = "Cannot update expense: Database connection not configured. Using dummy data mode.";
            throw new InvalidOperationException(_lastError);
        }

        try
        {
            await using var connection = await GetConnectionAsync();
            await using var command = new SqlCommand("sp_UpdateExpense", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.AddWithValue("@ExpenseId", request.ExpenseId);
            command.Parameters.AddWithValue("@CategoryId", request.CategoryId);
            command.Parameters.AddWithValue("@AmountMinor", (int)(request.Amount * 100));
            command.Parameters.AddWithValue("@ExpenseDate", request.ExpenseDate);
            command.Parameters.AddWithValue("@Description", (object?)request.Description ?? DBNull.Value);
            command.Parameters.AddWithValue("@ReceiptFile", (object?)request.ReceiptFile ?? DBNull.Value);

            await command.ExecuteNonQueryAsync();
        }
        catch (Exception ex)
        {
            _lastError = $"Error updating expense: {ex.Message} (File: ExpenseService.cs, Method: UpdateExpenseAsync)";
            _logger.LogError(ex, "Error updating expense {ExpenseId}", request.ExpenseId);
            throw;
        }
    }

    public async Task SubmitExpenseAsync(int expenseId)
    {
        if (_useDummyData)
        {
            _lastError = "Cannot submit expense: Database connection not configured. Using dummy data mode.";
            throw new InvalidOperationException(_lastError);
        }

        try
        {
            await using var connection = await GetConnectionAsync();
            await using var command = new SqlCommand("sp_SubmitExpense", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.AddWithValue("@ExpenseId", expenseId);

            await command.ExecuteNonQueryAsync();
        }
        catch (Exception ex)
        {
            _lastError = $"Error submitting expense: {ex.Message} (File: ExpenseService.cs, Method: SubmitExpenseAsync)";
            _logger.LogError(ex, "Error submitting expense {ExpenseId}", expenseId);
            throw;
        }
    }

    public async Task ApproveExpenseAsync(int expenseId, int reviewerId)
    {
        if (_useDummyData)
        {
            _lastError = "Cannot approve expense: Database connection not configured. Using dummy data mode.";
            throw new InvalidOperationException(_lastError);
        }

        try
        {
            await using var connection = await GetConnectionAsync();
            await using var command = new SqlCommand("sp_ApproveExpense", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.AddWithValue("@ExpenseId", expenseId);
            command.Parameters.AddWithValue("@ReviewerId", reviewerId);

            await command.ExecuteNonQueryAsync();
        }
        catch (Exception ex)
        {
            _lastError = $"Error approving expense: {ex.Message} (File: ExpenseService.cs, Method: ApproveExpenseAsync)";
            _logger.LogError(ex, "Error approving expense {ExpenseId}", expenseId);
            throw;
        }
    }

    public async Task RejectExpenseAsync(int expenseId, int reviewerId)
    {
        if (_useDummyData)
        {
            _lastError = "Cannot reject expense: Database connection not configured. Using dummy data mode.";
            throw new InvalidOperationException(_lastError);
        }

        try
        {
            await using var connection = await GetConnectionAsync();
            await using var command = new SqlCommand("sp_RejectExpense", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.AddWithValue("@ExpenseId", expenseId);
            command.Parameters.AddWithValue("@ReviewerId", reviewerId);

            await command.ExecuteNonQueryAsync();
        }
        catch (Exception ex)
        {
            _lastError = $"Error rejecting expense: {ex.Message} (File: ExpenseService.cs, Method: RejectExpenseAsync)";
            _logger.LogError(ex, "Error rejecting expense {ExpenseId}", expenseId);
            throw;
        }
    }

    public async Task DeleteExpenseAsync(int expenseId)
    {
        if (_useDummyData)
        {
            _lastError = "Cannot delete expense: Database connection not configured. Using dummy data mode.";
            throw new InvalidOperationException(_lastError);
        }

        try
        {
            await using var connection = await GetConnectionAsync();
            await using var command = new SqlCommand("sp_DeleteExpense", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.AddWithValue("@ExpenseId", expenseId);

            await command.ExecuteNonQueryAsync();
        }
        catch (Exception ex)
        {
            _lastError = $"Error deleting expense: {ex.Message} (File: ExpenseService.cs, Method: DeleteExpenseAsync)";
            _logger.LogError(ex, "Error deleting expense {ExpenseId}", expenseId);
            throw;
        }
    }

    public async Task<ExpenseStatistics> GetStatisticsAsync(int? userId = null)
    {
        if (_useDummyData) return GetDummyStatistics();

        try
        {
            await using var connection = await GetConnectionAsync();
            await using var command = new SqlCommand("sp_GetExpenseStatistics", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);

            await using var reader = await command.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return new ExpenseStatistics
                {
                    TotalExpenses = reader.GetInt32(reader.GetOrdinal("TotalExpenses")),
                    PendingApprovals = reader.GetInt32(reader.GetOrdinal("PendingApprovals")),
                    ApprovedAmountGBP = reader.GetDecimal(reader.GetOrdinal("ApprovedAmountGBP")),
                    ApprovedCount = reader.GetInt32(reader.GetOrdinal("ApprovedCount"))
                };
            }
            return new ExpenseStatistics();
        }
        catch (Exception ex)
        {
            _lastError = $"Error getting statistics: {ex.Message} (File: ExpenseService.cs, Method: GetStatisticsAsync)";
            _logger.LogError(ex, "Error getting statistics");
            return GetDummyStatistics();
        }
    }

    public async Task<List<Expense>> GetRecentExpensesAsync(int topN = 10)
    {
        if (_useDummyData) return GetDummyExpenses().Take(topN).ToList();

        try
        {
            var expenses = new List<Expense>();
            await using var connection = await GetConnectionAsync();
            await using var command = new SqlCommand("sp_GetRecentExpenses", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.AddWithValue("@TopN", topN);

            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                expenses.Add(MapExpenseFromReader(reader, includeReviewer: false));
            }
            return expenses;
        }
        catch (Exception ex)
        {
            _lastError = $"Error getting recent expenses: {ex.Message} (File: ExpenseService.cs, Method: GetRecentExpensesAsync)";
            _logger.LogError(ex, "Error getting recent expenses");
            return GetDummyExpenses().Take(topN).ToList();
        }
    }

    private Expense MapExpenseFromReader(SqlDataReader reader, bool includeReviewer = true)
    {
        var expense = new Expense
        {
            ExpenseId = reader.GetInt32(reader.GetOrdinal("ExpenseId")),
            UserId = reader.GetInt32(reader.GetOrdinal("UserId")),
            UserName = reader.GetString(reader.GetOrdinal("UserName")),
            CategoryId = reader.GetInt32(reader.GetOrdinal("CategoryId")),
            CategoryName = reader.GetString(reader.GetOrdinal("CategoryName")),
            StatusId = reader.GetInt32(reader.GetOrdinal("StatusId")),
            StatusName = reader.GetString(reader.GetOrdinal("StatusName")),
            AmountMinor = reader.GetInt32(reader.GetOrdinal("AmountMinor")),
            Currency = reader.GetString(reader.GetOrdinal("Currency")),
            ExpenseDate = reader.GetDateTime(reader.GetOrdinal("ExpenseDate")),
            Description = reader.IsDBNull(reader.GetOrdinal("Description")) ? null : reader.GetString(reader.GetOrdinal("Description")),
            CreatedAt = reader.GetDateTime(reader.GetOrdinal("CreatedAt"))
        };

        var submittedAtOrdinal = reader.GetOrdinal("SubmittedAt");
        if (!reader.IsDBNull(submittedAtOrdinal))
            expense.SubmittedAt = reader.GetDateTime(submittedAtOrdinal);

        if (includeReviewer)
        {
            try
            {
                var reviewedByOrdinal = reader.GetOrdinal("ReviewedBy");
                if (!reader.IsDBNull(reviewedByOrdinal))
                    expense.ReviewedBy = reader.GetInt32(reviewedByOrdinal);

                var reviewerNameOrdinal = reader.GetOrdinal("ReviewerName");
                if (!reader.IsDBNull(reviewerNameOrdinal))
                    expense.ReviewerName = reader.GetString(reviewerNameOrdinal);

                var reviewedAtOrdinal = reader.GetOrdinal("ReviewedAt");
                if (!reader.IsDBNull(reviewedAtOrdinal))
                    expense.ReviewedAt = reader.GetDateTime(reviewedAtOrdinal);
            }
            catch { }
        }

        return expense;
    }

    // Dummy data for when database is not available
    private static List<ExpenseCategory> GetDummyCategories() => new()
    {
        new ExpenseCategory { CategoryId = 1, CategoryName = "Travel", IsActive = true },
        new ExpenseCategory { CategoryId = 2, CategoryName = "Meals", IsActive = true },
        new ExpenseCategory { CategoryId = 3, CategoryName = "Supplies", IsActive = true },
        new ExpenseCategory { CategoryId = 4, CategoryName = "Accommodation", IsActive = true },
        new ExpenseCategory { CategoryId = 5, CategoryName = "Other", IsActive = true }
    };

    private static List<ExpenseStatus> GetDummyStatuses() => new()
    {
        new ExpenseStatus { StatusId = 1, StatusName = "Draft" },
        new ExpenseStatus { StatusId = 2, StatusName = "Submitted" },
        new ExpenseStatus { StatusId = 3, StatusName = "Approved" },
        new ExpenseStatus { StatusId = 4, StatusName = "Rejected" }
    };

    private static List<User> GetDummyUsers() => new()
    {
        new User { UserId = 1, UserName = "Alice Example", Email = "alice@example.co.uk", RoleId = 1, RoleName = "Employee", ManagerId = 2, IsActive = true },
        new User { UserId = 2, UserName = "Bob Manager", Email = "bob.manager@example.co.uk", RoleId = 2, RoleName = "Manager", IsActive = true }
    };

    private static List<Expense> GetDummyExpenses() => new()
    {
        new Expense { ExpenseId = 1, UserId = 1, UserName = "Alice Example", CategoryId = 1, CategoryName = "Travel", StatusId = 2, StatusName = "Submitted", AmountMinor = 2540, ExpenseDate = DateTime.Now.AddDays(-7), Description = "Taxi from airport to client site", CreatedAt = DateTime.Now.AddDays(-7), SubmittedAt = DateTime.Now.AddDays(-6) },
        new Expense { ExpenseId = 2, UserId = 1, UserName = "Alice Example", CategoryId = 2, CategoryName = "Meals", StatusId = 3, StatusName = "Approved", AmountMinor = 1425, ExpenseDate = DateTime.Now.AddDays(-14), Description = "Client lunch meeting", CreatedAt = DateTime.Now.AddDays(-14), SubmittedAt = DateTime.Now.AddDays(-13), ReviewedBy = 2, ReviewerName = "Bob Manager", ReviewedAt = DateTime.Now.AddDays(-12) },
        new Expense { ExpenseId = 3, UserId = 1, UserName = "Alice Example", CategoryId = 3, CategoryName = "Supplies", StatusId = 1, StatusName = "Draft", AmountMinor = 799, ExpenseDate = DateTime.Now.AddDays(-2), Description = "Office stationery", CreatedAt = DateTime.Now.AddDays(-2) },
        new Expense { ExpenseId = 4, UserId = 1, UserName = "Alice Example", CategoryId = 4, CategoryName = "Accommodation", StatusId = 3, StatusName = "Approved", AmountMinor = 12300, ExpenseDate = DateTime.Now.AddDays(-30), Description = "Hotel during client visit", CreatedAt = DateTime.Now.AddDays(-30), SubmittedAt = DateTime.Now.AddDays(-29), ReviewedBy = 2, ReviewerName = "Bob Manager", ReviewedAt = DateTime.Now.AddDays(-28) }
    };

    private static ExpenseStatistics GetDummyStatistics() => new()
    {
        TotalExpenses = 4,
        PendingApprovals = 1,
        ApprovedAmountGBP = 137.25m,
        ApprovedCount = 2
    };
}
