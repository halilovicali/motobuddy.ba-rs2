using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Motobuddy.Services.Services;

namespace Motobuddy.WebAPI.Filters;

public sealed class ApiExceptionFilter : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        var problem = context.Exception switch
        {
            ServiceException e => new ProblemDetails { Status = e.StatusCode, Detail = e.Message },
            DbUpdateConcurrencyException => new ProblemDetails
            {
                Status = 409, Detail = "This record changed. Reload it and retry the action."
            },
            _ => null
        };
        if (problem is null)
            return;

        context.Result = new ObjectResult(problem) { StatusCode = problem.Status };
        context.ExceptionHandled = true;
    }
}
