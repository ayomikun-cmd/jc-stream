using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CovenantMedia.Infrastructure;

// Reject expired form tokens without leaving the administrator on a blank 400 page.
public sealed class AdminSessionRecoveryFilter : IAlwaysRunResultFilter
{
    public void OnResultExecuting(ResultExecutingContext context)
    {
        if (!context.HttpContext.Request.Path.StartsWithSegments("/Admin")) return;
        context.HttpContext.Response.Headers.CacheControl = "no-store, no-cache";
        if (context.Result is AntiforgeryValidationFailedResult)
            context.Result = new RedirectResult("/Admin/Account/Login?expired=true");
    }
    public void OnResultExecuted(ResultExecutedContext context) { }
}
