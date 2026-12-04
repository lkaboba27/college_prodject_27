using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace SubHub.Desktop.Services;

public class ApiClient
{
    private readonly HttpClient _http;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    public string? UserName { get; private set; }
    public bool IsConnected { get; private set; }

    public ApiClient(string baseUrl) { _http = new HttpClient { BaseAddress = new Uri(baseUrl), Timeout = TimeSpan.FromSeconds(15) }; }

    public async Task<bool> LoginAsync(string email, string password)
    {
        using var res = await _http.PostAsJsonAsync("api/auth/login", new { email, password });
        if (res.StatusCode == System.Net.HttpStatusCode.Unauthorized) return false;
        var auth = await Read<AuthResponse>(res);
        if (auth.Role != "admin") throw new InvalidOperationException("Доступ только для администраторов");
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        UserName = auth.FullName; IsConnected = true;
        return true;
    }

    private static async Task<T> Read<T>(HttpResponseMessage res)
    {
        if (!res.IsSuccessStatusCode)
        {
            var body = await res.Content.ReadAsStringAsync();
            string msg = res.StatusCode == System.Net.HttpStatusCode.Unauthorized ? "Сеанс завершён. Войдите заново." : $"Ошибка API ({(int)res.StatusCode})";
            try
            {
                using var payload = JsonDocument.Parse(body);
                if (payload.RootElement.TryGetProperty("message", out var message)) msg = message.GetString() ?? msg;
                else if (payload.RootElement.TryGetProperty("errors", out var errors))
                    msg = string.Join(Environment.NewLine, errors.EnumerateObject().SelectMany(e => e.Value.EnumerateArray()).Select(v => v.GetString()));
            }
            catch (JsonException) { }
            throw new HttpRequestException(msg);
        }
        if (res.StatusCode == System.Net.HttpStatusCode.NoContent) return default!;
        return (await res.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private static async Task<T> ReadResponse<T>(Task<HttpResponseMessage> response)
    {
        using var res = await response;
        return await Read<T>(res);
    }

    public Task<T> Get<T>(string url) => ReadResponse<T>(_http.GetAsync(url));
    public Task<T> Post<T>(string url, object body) => ReadResponse<T>(_http.PostAsJsonAsync(url, body));
    public Task Put(string url, object body) => ReadResponse<object>(_http.PutAsJsonAsync(url, body));
    public Task Patch(string url, object body) => ReadResponse<object>(_http.PatchAsync(url, JsonContent.Create(body)));
    public Task Delete(string url) => ReadResponse<object>(_http.DeleteAsync(url));

    // доменные методы
    public Task<DashboardDto> Dashboard() => Get<DashboardDto>("api/admin/reports/dashboard");
    public Task<List<CategoryDto>> Categories() => Get<List<CategoryDto>>("api/admin/services/categories");
    public Task<List<ServiceDto>> Services(string? search = null) => Get<List<ServiceDto>>($"api/admin/services?search={Uri.EscapeDataString(search ?? "")}");
    public Task<PagedResult<SubscriptionDto>> Subscriptions(string? status, int? serviceId, string? search, int page, int pageSize) =>
        Get<PagedResult<SubscriptionDto>>($"api/admin/subscriptions?status={status}&serviceId={serviceId}&search={Uri.EscapeDataString(search ?? "")}&page={page}&pageSize={pageSize}");
    public Task SetSubscriptionStatus(int id, string status) => Patch($"api/admin/subscriptions/{id}/status", status);
    public Task<List<UserAdminDto>> Users(string? search) => Get<List<UserAdminDto>>($"api/admin/users?search={Uri.EscapeDataString(search ?? "")}");
    public Task BlockUser(int id, bool blocked) => Patch($"api/admin/users/{id}/block", blocked);
    public Task<List<RevenuePoint>> Revenue(DateOnly from, DateOnly to) => Get<List<RevenuePoint>>($"api/admin/reports/revenue?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}");
    public Task<List<StatusCount>> StatusSummary() => Get<List<StatusCount>>("api/admin/reports/status-summary");
    public Task<List<TopService>> TopServices() => Get<List<TopService>>("api/admin/reports/top-services");
    public Task<List<AuditRow>> Audit() => Get<List<AuditRow>>("api/admin/audit");
    public Task RunMaintenance() => Post<object>("api/admin/reports/run-maintenance", new { });
}
