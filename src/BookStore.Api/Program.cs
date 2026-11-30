using BookStore.Api.ErrorHandling;
using BookStore.Api.Extensions;
using BookStore.Api.Middleware;
using BookStore.Api.Validation;
using BookStore.Application;
using BookStore.Application.Auth;
using BookStore.Application.Maintenance;
using BookStore.Application.Orders;
using BookStore.Infrastructure;
using BookStore.Infrastructure.Storage;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, services, logger) => logger
    .ReadFrom.Configuration(context.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext());

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddApplication();
builder.Services.Configure<AuthOptions>(builder.Configuration.GetSection(AuthOptions.SectionName));
builder.Services.AddOptions<ShippingOptions>()
    .Bind(builder.Configuration.GetSection(ShippingOptions.SectionName))
    .Validate(o => o.Fee >= 0 && o.FreeThreshold >= 0 && o.Fee == decimal.Truncate(o.Fee) && o.FreeThreshold == decimal.Truncate(o.FreeThreshold),
        "Shipping:Fee và Shipping:FreeThreshold phải là số đồng nguyên không âm.")
    .ValidateOnStart();
builder.Services.AddOptions<OrderOptions>()
    .Bind(builder.Configuration.GetSection(OrderOptions.SectionName))
    .Validate(o => o.PendingExpiryMinutes is > 0 and <= OrderOptions.MaxPendingExpiryMinutes,
        $"Order:PendingExpiryMinutes phải từ 1 đến {OrderOptions.MaxPendingExpiryMinutes}.")
    .Validate(o => o.ExpiryJobIntervalSeconds > 0 && o.ExpiryJobBatchSize is > 0 and <= OrderOptions.MaxExpiryJobBatchSize,
        $"Order:ExpiryJobIntervalSeconds phải lớn hơn 0 và Order:ExpiryJobBatchSize phải từ 1 đến {OrderOptions.MaxExpiryJobBatchSize}.")
    .ValidateOnStart();
builder.Services.AddOptions<DataCleanupOptions>()
    .Bind(builder.Configuration.GetSection(DataCleanupOptions.SectionName))
    .Validate(o => o.IsValid(),
        $"Cleanup:* phải lớn hơn 0 và Cleanup:BatchSize không quá {DataCleanupOptions.MaxBatchSize}.")
    .ValidateOnStart();
builder.Services.AddAppAuthentication();
builder.Services.AddAppForwardedHeaders(builder.Configuration);
builder.Services.AddAppCors(builder.Configuration, builder.Environment);
builder.Services.AddAppRateLimiting(builder.Configuration);
builder.Services.AddControllers(options => options.Filters.Add<ValidationFilter>());
builder.Services.AddProblemDetails(options =>
    options.CustomizeProblemDetails = ctx =>
        ctx.ProblemDetails.Extensions["traceId"] = ctx.HttpContext.TraceIdentifier);
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddSwaggerWithJwt();

var app = builder.Build();
app.WarnIfNoTrustedProxies();

// Xử lý ForwardedHeaders đầu tiên để HTTPS redirection, log và rate limiter nhận đúng scheme/IP thật sau proxy.
app.UseForwardedHeaders();
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseSerilogRequestLogging();
app.UseExceptionHandler();
app.UseStatusCodePages();

// Swagger bật ở mọi môi trường để có link demo công khai; tắt bằng Swagger__Enabled=false.
if (app.Configuration.GetValue("Swagger:Enabled", true))
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

if (app.Environment.IsProduction())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseCors();

// Phục vụ ảnh đã upload (chỉ khi storage là Local); cloud storage có URL riêng nên không cần.
if (app.Services.GetService<LocalFileStorage>() is { } localStorage)
{
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(localStorage.RootPath),
        RequestPath = LocalFileStorage.PublicBasePath,
        // Chỉ phục vụ đúng loại ảnh do pipeline sinh ra (webp); đuôi khác trả 404.
        ContentTypeProvider = new FileExtensionContentTypeProvider(new Dictionary<string, string> { [".webp"] = "image/webp" }),
        ServeUnknownFileTypes = false,
        OnPrepareResponse = ctx =>
        {
            ctx.Context.Response.Headers.XContentTypeOptions = "nosniff";
            // Tên file là GUID bất biến nên cache được; để ngắn phòng khi file bị xóa.
            ctx.Context.Response.Headers.CacheControl = "public, max-age=3600";
        },
    });
}

// Đặt UseAuthentication trước UseRateLimiter để global limiter phân nhóm được theo user id khi đã đăng nhập.
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapControllers();

app.Run();

// Cần để WebApplicationFactory trong integration test tham chiếu được entry point.
public partial class Program;
