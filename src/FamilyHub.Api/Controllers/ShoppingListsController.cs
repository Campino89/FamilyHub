using FamilyHub.Application.Shopping;
using FamilyHub.Domain.Shopping;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using FamilyHub.Api.Families;

namespace FamilyHub.Api.Controllers;

[ApiController]
[Authorize(Policy = FamilyAccessAuthorization.Policy)]
[Route("api/shoppinglists/{year:int}/{calendarWeek:int}")]
public sealed class ShoppingListsController(ShoppingListService service) : ControllerBase
{
    [HttpGet]
    public Task<ActionResult<ShoppingListResponse>> Get(
        int year, int calendarWeek, CancellationToken cancellationToken) =>
        Execute(() => service.GetAsync(year, calendarWeek, cancellationToken));

    [HttpPost("generate")]
    public Task<ActionResult<ShoppingListResponse>> Generate(
        int year, int calendarWeek, CancellationToken cancellationToken) =>
        Execute(() => service.GenerateAsync(year, calendarWeek, cancellationToken));

    [HttpPost("items")]
    public Task<ActionResult<ShoppingListResponse>> AddItem(
        int year, int calendarWeek, AddShoppingListItemRequest request,
        CancellationToken cancellationToken) =>
        Execute(async () => await service.AddItemAsync(
            year, calendarWeek, request.Name ?? string.Empty, cancellationToken));

    [HttpPut("items/{itemId:guid}")]
    public async Task<ActionResult<ShoppingListResponse>> SetCompleted(
        int year, int calendarWeek, Guid itemId,
        SetShoppingListItemCompletedRequest request, CancellationToken cancellationToken)
    {
        if (request.IsCompleted is null)
            return BadRequest(new { message = "IsCompleted muss angegeben werden." });

        return await Execute(() => service.SetCompletedAsync(
            year, calendarWeek, itemId, request.IsCompleted.Value, cancellationToken));
    }

    [HttpDelete("items/{itemId:guid}")]
    public async Task<IActionResult> DeleteItem(
        int year, int calendarWeek, Guid itemId, CancellationToken cancellationToken)
    {
        try
        {
            return await service.DeleteItemAsync(year, calendarWeek, itemId, cancellationToken)
                ? NoContent()
                : NotFound();
        }
        catch (ArgumentOutOfRangeException ex) when (ex.ParamName is "year" or "calendarWeek")
        {
            return InvalidInput(ex);
        }
    }

    private async Task<ActionResult<ShoppingListResponse>> Execute(
        Func<Task<ShoppingList?>> operation)
    {
        try
        {
            var list = await operation();
            if (list is null)
                return NotFound();

            return Ok(ToResponse(list));
        }
        catch (ArgumentException ex) when (ex.ParamName is "year" or "calendarWeek" or "name")
        {
            return InvalidInput(ex);
        }
    }

    private BadRequestObjectResult InvalidInput(ArgumentException exception)
    {
        var message = exception.ParamName is "year" or "calendarWeek"
            ? "Ungültiges Jahr oder ungültige Kalenderwoche."
            : "Der Name muss zwischen 1 und 200 Zeichen lang sein.";

        return BadRequest(new { message });
    }

    private static ShoppingListResponse ToResponse(ShoppingList list) =>
        new(list.Id, list.Year, list.CalendarWeek, list.Items
            .OrderBy(x => x.IsCompleted)
            .ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .Select(x => new ShoppingListItemResponse(
                x.Id, x.Name, x.IsCompleted, x.Source.ToString()))
            .ToArray());
}

public sealed record AddShoppingListItemRequest(string? Name);
public sealed record SetShoppingListItemCompletedRequest(bool? IsCompleted);
public sealed record ShoppingListResponse(Guid Id, int Year, int CalendarWeek,
    IReadOnlyList<ShoppingListItemResponse> Items);
public sealed record ShoppingListItemResponse(Guid Id, string Name, bool IsCompleted, string Source);
