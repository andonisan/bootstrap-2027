using Bootstrap.BuildingBlocks.Features;
using Bootstrap.BuildingBlocks.Http;
using Bootstrap.Modules.Todos.Features;
using Bootstrap.Modules.Todos.Persistence;
using Bootstrap.Modules.Todos.Telemetry;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Bootstrap.Modules.Todos.Endpoints;

/// <summary>The routes of Todos. The handlers are in <see cref="ListEndpoints"/> and <see cref="ItemEndpoints"/>.</summary>
internal static class TodosEndpoints
{
    public static void MapTodosEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var lists = endpoints.MapGroup("/api/lists").WithTags("Todos");

        lists.MapGet("/", ListEndpoints.GetListsAsync)
            .WithName("GetLists").WithSummary("Every list, oldest first, with how many items it has and how many are done.");
        lists.MapPost("/", ListEndpoints.CreateListAsync).AddEndpointFilter<ValidationFilter<CreateListRequest>>()
            .WithName("CreateList").WithSummary("Creates an empty list.")
            .ProducesValidationProblem().ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        lists.MapGet("/{listId:guid}", ListEndpoints.GetListAsync)
            .WithName("GetList").WithSummary("A list and its items, oldest first, each with whether it is overdue today.")
            .ProducesProblem(StatusCodes.Status404NotFound);
        lists.MapPost("/{listId:guid}/items", ItemEndpoints.AddItemAsync).AddEndpointFilter<ValidationFilter<AddItemRequest>>()
            .WithName("AddItem").WithSummary("Adds an item to a list, with an optional due date and assignee.")
            .ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        var itemRoutes = lists.MapGroup("/{listId:guid}/items/{itemId:guid}");
        itemRoutes.MapPost("/complete", ItemEndpoints.CompleteItemAsync)
            .WithName("CompleteItem").WithSummary("Marks an item as done. Completing a done item changes nothing.")
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);
        itemRoutes.MapPost("/reopen", ItemEndpoints.ReopenItemAsync)
            .WithName("ReopenItem").WithSummary("Marks a done item as not done.")
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);
        itemRoutes.MapPut("/assignee", ItemEndpoints.AssignItemAsync)
            .AddEndpointFilter<ValidationFilter<AssignItemRequest>>()
            .WithName("AssignItem").WithSummary("Sets or clears an item's assignee.")
            .ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        itemRoutes.MapPut("/due-date", ItemEndpoints.SetItemDueDateAsync)
            .WithName("SetItemDueDate").WithSummary("Sets or clears an item's due date. Behind the due-dates flag: 404 while it is off.")
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict)
            .RequireFlag(TodosFlags.DueDates);
    }
}

/// <summary>What every write endpoint needs, bound from the container with [AsParameters].</summary>
internal readonly record struct TodosServices(TodosDbContext Db, TimeProvider Clock, TodosTelemetry Telemetry);
