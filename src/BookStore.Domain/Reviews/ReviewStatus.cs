using System.Text.Json.Serialization;

namespace BookStore.Domain.Reviews;

/// <summary>Trạng thái hiển thị của review (PRD mục 5). Review <see cref="Hidden"/> không tính vào điểm sách.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ReviewStatus
{
    Visible,
    Hidden,
}
