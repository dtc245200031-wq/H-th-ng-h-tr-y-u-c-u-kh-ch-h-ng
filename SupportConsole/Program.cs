using System.Net.Http.Json;

var baseUrl = args.FirstOrDefault() ?? "http://localhost:5100";
using var client = new HttpClient { BaseAddress = new Uri(baseUrl) };

while (true)
{
    Console.WriteLine();
    Console.WriteLine("=== HỆ THỐNG HỖ TRỢ YÊU CẦU KHÁCH HÀNG ===");
    Console.WriteLine("1. Tạo yêu cầu hỗ trợ");
    Console.WriteLine("2. Tra cứu danh sách/chi tiết yêu cầu");
    Console.WriteLine("3. Đưa yêu cầu mới vào queue");
    Console.WriteLine("4. Gán thủ công nhân viên xử lý");
    Console.WriteLine("5. Cập nhật trạng thái yêu cầu");
    Console.WriteLine("0. Thoát");
    Console.Write("Chọn chức năng: ");

    switch (Console.ReadLine()?.Trim())
    {
        case "1":
            await CreateTicketAsync();
            break;
        case "2":
            await QueryTicketsAsync();
            break;
        case "3":
            await QueueTicketAsync();
            break;
        case "4":
            await AssignTicketAsync();
            break;
        case "5":
            await UpdateStatusAsync();
            break;
        case "0":
            return;
        default:
            Console.WriteLine("Lựa chọn không hợp lệ.");
            break;
    }
}

async Task CreateTicketAsync()
{
    Console.Write("RequesterId: ");
    var requesterId = Console.ReadLine() ?? "";
    Console.Write("Tiêu đề: ");
    var subject = Console.ReadLine() ?? "";
    Console.Write("Nội dung: ");
    var description = Console.ReadLine() ?? "";
    Console.WriteLine("Mức ưu tiên: Low, Normal, High, Urgent");
    Console.Write("Nhập mức ưu tiên (mặc định Normal): ");
    var priorityInput = Console.ReadLine()?.Trim();
    var priority = new[] { "Low", "Normal", "High", "Urgent" }
        .FirstOrDefault(value => string.Equals(value, priorityInput, StringComparison.OrdinalIgnoreCase))
        ?? "Normal";

    using var response = await client.PostAsJsonAsync("/tickets",
        new { requesterId, subject, description, priority });
    var body = await response.Content.ReadAsStringAsync();
    Console.WriteLine($"{(int)response.StatusCode} {response.ReasonPhrase}");
    Console.WriteLine(body);
}

async Task QueryTicketsAsync()
{
    Console.Write("Nhập mã yêu cầu (bỏ trống để xem danh sách): ");
    var input = Console.ReadLine()?.Trim();

    if (int.TryParse(input, out var id))
    {
        using var response = await client.GetAsync($"/tickets/{id}");
        Console.WriteLine(await response.Content.ReadAsStringAsync());
        return;
    }

    using var listResponse = await client.GetAsync("/tickets");
    Console.WriteLine(await listResponse.Content.ReadAsStringAsync());
}

async Task QueueTicketAsync()
{
    Console.Write("Mã yêu cầu: ");
    if (!int.TryParse(Console.ReadLine(), out var id))
    {
        Console.WriteLine("Mã yêu cầu không hợp lệ.");
        return;
    }

    using var response = await client.PostAsync($"/tickets/{id}/queue", null);
    Console.WriteLine(await response.Content.ReadAsStringAsync());
}

async Task AssignTicketAsync()
{
    Console.Write("Mã yêu cầu: ");
    if (!int.TryParse(Console.ReadLine(), out var id))
    {
        Console.WriteLine("Mã yêu cầu không hợp lệ.");
        return;
    }

    Console.Write("AssigneeId: ");
    var assigneeId = Console.ReadLine() ?? "";
    using var response = await client.PostAsJsonAsync($"/tickets/{id}/assign",
        new { assigneeId });
    Console.WriteLine(await response.Content.ReadAsStringAsync());
}

async Task UpdateStatusAsync()
{
    Console.Write("Mã yêu cầu: ");
    if (!int.TryParse(Console.ReadLine(), out var id))
    {
        Console.WriteLine("Mã yêu cầu không hợp lệ.");
        return;
    }

    Console.WriteLine("Trạng thái: New, Assigned, InProgress, Resolved");
    Console.Write("Nhập trạng thái: ");
    var status = Console.ReadLine()?.Trim();
    if (string.IsNullOrWhiteSpace(status))
    {
        Console.WriteLine("Trạng thái không hợp lệ.");
        return;
    }

    using var response = await client.PatchAsJsonAsync($"/tickets/{id}/status",
        new { status });
    Console.WriteLine(await response.Content.ReadAsStringAsync());
}
