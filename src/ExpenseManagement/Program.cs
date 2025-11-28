using ExpenseManagement.Services;
using ExpenseManagement.Models;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorPages();
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Expense Management API",
        Version = "v1",
        Description = "API for managing expenses in the Expense Management System"
    });
});

// Register application services
builder.Services.AddScoped<IExpenseService, ExpenseService>();
builder.Services.AddScoped<IChatService, ChatService>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

// Enable Swagger in all environments
app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "Expense Management API v1");
    c.RoutePrefix = "api-docs";
});

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthorization();

app.MapRazorPages();
app.MapControllers();

// Map API endpoints
app.MapGet("/api/categories", async (IExpenseService service) =>
{
    var categories = await service.GetCategoriesAsync();
    return Results.Ok(categories);
})
.WithName("GetCategories");

app.MapGet("/api/statuses", async (IExpenseService service) =>
{
    var statuses = await service.GetStatusesAsync();
    return Results.Ok(statuses);
})
.WithName("GetStatuses");

app.MapGet("/api/users", async (IExpenseService service) =>
{
    var users = await service.GetUsersAsync();
    return Results.Ok(users);
})
.WithName("GetUsers");

app.MapGet("/api/users/{id}", async (int id, IExpenseService service) =>
{
    var user = await service.GetUserByIdAsync(id);
    return user != null ? Results.Ok(user) : Results.NotFound();
})
.WithName("GetUserById");

app.MapGet("/api/expenses", async (int? userId, int? statusId, int? categoryId, string? searchTerm, IExpenseService service) =>
{
    var expenses = await service.GetExpensesAsync(userId, statusId, categoryId, searchTerm: searchTerm);
    return Results.Ok(expenses);
})
.WithName("GetExpenses");

app.MapGet("/api/expenses/{id}", async (int id, IExpenseService service) =>
{
    var expense = await service.GetExpenseByIdAsync(id);
    return expense != null ? Results.Ok(expense) : Results.NotFound();
})
.WithName("GetExpenseById");

app.MapGet("/api/expenses/pending", async (int? managerId, IExpenseService service) =>
{
    var expenses = await service.GetPendingExpensesAsync(managerId);
    return Results.Ok(expenses);
})
.WithName("GetPendingExpenses");

app.MapGet("/api/expenses/recent", async (int? topN, IExpenseService service) =>
{
    var expenses = await service.GetRecentExpensesAsync(topN ?? 10);
    return Results.Ok(expenses);
})
.WithName("GetRecentExpenses");

app.MapGet("/api/statistics", async (int? userId, IExpenseService service) =>
{
    var stats = await service.GetStatisticsAsync(userId);
    return Results.Ok(stats);
})
.WithName("GetStatistics");

app.MapPost("/api/expenses", async (CreateExpenseRequest request, IExpenseService service) =>
{
    try
    {
        var id = await service.CreateExpenseAsync(request);
        return Results.Created($"/api/expenses/{id}", new { id });
    }
    catch (Exception ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
})
.WithName("CreateExpense");

app.MapPut("/api/expenses/{id}", async (int id, UpdateExpenseRequest request, IExpenseService service) =>
{
    try
    {
        request.ExpenseId = id;
        await service.UpdateExpenseAsync(request);
        return Results.NoContent();
    }
    catch (Exception ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
})
.WithName("UpdateExpense");

app.MapPost("/api/expenses/{id}/submit", async (int id, IExpenseService service) =>
{
    try
    {
        await service.SubmitExpenseAsync(id);
        return Results.Ok(new { message = "Expense submitted successfully" });
    }
    catch (Exception ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
})
.WithName("SubmitExpense");

app.MapPost("/api/expenses/{id}/approve", async (int id, int reviewerId, IExpenseService service) =>
{
    try
    {
        await service.ApproveExpenseAsync(id, reviewerId);
        return Results.Ok(new { message = "Expense approved successfully" });
    }
    catch (Exception ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
})
.WithName("ApproveExpense");

app.MapPost("/api/expenses/{id}/reject", async (int id, int reviewerId, IExpenseService service) =>
{
    try
    {
        await service.RejectExpenseAsync(id, reviewerId);
        return Results.Ok(new { message = "Expense rejected successfully" });
    }
    catch (Exception ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
})
.WithName("RejectExpense");

app.MapDelete("/api/expenses/{id}", async (int id, IExpenseService service) =>
{
    try
    {
        await service.DeleteExpenseAsync(id);
        return Results.NoContent();
    }
    catch (Exception ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
})
.WithName("DeleteExpense");

app.MapPost("/api/chat", async (ChatRequest request, IChatService service) =>
{
    var response = await service.SendMessageAsync(request);
    return Results.Ok(response);
})
.WithName("Chat");

app.Run();
