using System;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using PetInsurance.Exceptions;

namespace PetInsurance.Middleware;

public class GlobalExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;
    private readonly IHostEnvironment _env;

    public GlobalExceptionMiddleware(
        RequestDelegate next,
        ILogger<GlobalExceptionMiddleware> logger,
        IHostEnvironment env)
    {
        _next = next;
        _logger = logger;
        _env = env;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (BusinessRuleException ex)
        {
            context.Response.StatusCode = (int)HttpStatusCode.BadRequest;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(JsonSerializer.Serialize(new
            {
                Message = ex.Message
            }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception occurred (TraceId: {TraceId})", context.TraceIdentifier);

            context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;

            if (_env.IsDevelopment())
            {
                await context.Response.WriteAsJsonAsync(new
                {
                    Message = ex.Message,
                    InnerException = ex.InnerException?.Message,
                    StackTrace = ex.StackTrace,
                    TraceId = context.TraceIdentifier
                });
            }
            else
            {
                await context.Response.WriteAsJsonAsync(new
                {
                    Message = "An unexpected error occurred.",
                    TraceId = context.TraceIdentifier
                });
            }
        }
    }
}
