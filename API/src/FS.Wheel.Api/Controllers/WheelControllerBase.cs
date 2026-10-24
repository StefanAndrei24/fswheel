using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace FS.Wheel.Api.Controllers;

public abstract class WheelControllerBase : ControllerBase
{
    protected ObjectResult ApiProblem(
        int status,
        string title,
        string detail,
        string code)
    {
        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = detail,
            Instance = HttpContext.Request.Path,
        };
        problem.Extensions["code"] = code;
        problem.Extensions["traceId"] =
            Activity.Current?.Id ?? HttpContext.TraceIdentifier;
        return StatusCode(status, problem);
    }

    protected bool TryReadIfMatch(out byte[] rowVersion)
    {
        rowVersion = [];
        var rawValue = Request.Headers.IfMatch.ToString();
        if (rawValue.Length < 3
            || rawValue.StartsWith("W/", StringComparison.OrdinalIgnoreCase)
            || rawValue[0] != '"'
            || rawValue[^1] != '"')
        {
            return false;
        }

        try
        {
            rowVersion = Convert.FromBase64String(rawValue[1..^1]);
            return rowVersion.Length > 0;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    protected static string FormatETag(byte[] rowVersion)
    {
        return $"\"{Convert.ToBase64String(rowVersion)}\"";
    }
}
