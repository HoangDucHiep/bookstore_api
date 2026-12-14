using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BookStore.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddBookDiscountPriceCheckConstraint : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "CK_Books_DiscountPrice",
                table: "Books",
                sql: "\"DiscountPrice\" IS NULL OR (\"DiscountPrice\" >= 0 AND \"DiscountPrice\" < \"Price\")");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Books_DiscountPrice",
                table: "Books");
        }
    }
}
