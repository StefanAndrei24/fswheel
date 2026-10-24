using FS.Wheel.Core.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace FS.Wheel.Api.Authentication;

internal sealed class AccountExceptionFilter : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        if (context.Exception is DbUpdateConcurrencyException)
        {
            var conflict = new ProblemDetails { Status = 409, Title = "The resource changed. Refresh and try again." };
            conflict.Extensions["code"] = "resource.conflict";
            context.Result = new ObjectResult(conflict) { StatusCode = 409 };
            context.ExceptionHandled = true;
            return;
        }
        if (context.Exception is not AccountException && context.Exception is not ArgumentException) return;
        var error = context.Exception as AccountException;
        var problem = new ProblemDetails
        {
            Status = error?.Status ?? 400,
            Title = context.Exception.Message,
        };
        problem.Extensions["code"] = error?.Code ?? "request.invalid";
        context.Result = new ObjectResult(problem) { StatusCode = problem.Status };
        context.ExceptionHandled = true;
    }
}
