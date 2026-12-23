using FluentValidation;
using Khayaal.Application;
using Khayaal.Domain;

namespace Khayaal.Api.Http;

public static class ResultExtensions
{
    public static IResult ToHttp(this Result result) => result.Ok ? Results.NoContent() : Problem(result.Error!);
    public static IResult ToHttp<T>(this Result<T> result) => result.Ok ? Results.Ok(result.Value) : Problem(result.Error!);

    private static IResult Problem(Error error) => Results.Problem(
        statusCode: error.Kind switch
        {
            ErrorKind.NotFound => StatusCodes.Status404NotFound,
            ErrorKind.Conflict => StatusCodes.Status409Conflict,
            ErrorKind.Forbidden => StatusCodes.Status403Forbidden,
            _ => StatusCodes.Status400BadRequest,
        },
        title: error.Code,
        extensions: new Dictionary<string, object?> { ["code"] = error.Code, ["data"] = error.Data });
}

/// <summary>Runs the FluentValidation validator of every request body. Field errors are codes the UI translates.</summary>
public sealed class ValidationFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        foreach (var argument in context.Arguments)
        {
            if (argument is null || context.HttpContext.RequestServices.GetService(typeof(IValidator<>).MakeGenericType(argument.GetType())) is not IValidator validator) continue;
            var result = await validator.ValidateAsync(new ValidationContext<object>(argument), context.HttpContext.RequestAborted);
            if (!result.IsValid)
                return Results.ValidationProblem(
                    result.Errors.GroupBy(e => string.Join('.', e.PropertyName.Split('.').Select(p => char.ToLowerInvariant(p[0]) + p[1..])))
                        .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorCode.Replace("Validator", "")).Distinct().ToArray()),
                    title: "validation", extensions: new Dictionary<string, object?> { ["code"] = "validation" });
        }
        return await next(context);
    }
}

/// <summary>Seeing deleted records is part of being allowed to restore them.</summary>
public sealed class DeletedListFilter(ICurrentUser user) : IEndpointFilter
{
    public ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next) =>
        string.Equals(context.HttpContext.Request.Query["deleted"], "true", StringComparison.OrdinalIgnoreCase) && !user.Can(Permissions.Restore)
            ? ValueTask.FromResult<object?>(Results.Forbid()) : next(context);
}
