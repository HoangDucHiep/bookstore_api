using System.Text.Json.Serialization;

namespace BookStore.Domain.Users;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum UserRole
{
    Customer,
    Admin,
}
