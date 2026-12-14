using System.Text.Json.Serialization;

namespace BookStore.Domain.Email;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum EmailStatus
{
    Pending,
    Sent,
    Failed,
}
