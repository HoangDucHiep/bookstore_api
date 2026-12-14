using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BookStore.Infrastructure.Migrations
{
    /// <summary>
    /// Đưa Review về PRD mục 5 mà giữ dữ liệu cũ: Comment → Content, IsHidden → Status, thêm Title và OrderId.
    /// OrderId được backfill bằng đơn Completed gần nhất của user chứa sách; review chỉ tạo được khi có đơn như vậy
    /// nên mọi dòng cũ đều có giá trị trước khi cột chuyển sang NOT NULL.
    /// </summary>
    public partial class AlignReviewWithPrd : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "Comment",
                table: "Reviews",
                newName: "Content");

            migrationBuilder.AddColumn<string>(
                name: "Title",
                table: "Reviews",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "Reviews",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Visible");

            migrationBuilder.Sql("""
                UPDATE "Reviews" SET "Status" = CASE WHEN "IsHidden" THEN 'Hidden' ELSE 'Visible' END;
                """);

            migrationBuilder.AlterColumn<string>(
                name: "Status",
                table: "Reviews",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20,
                oldDefaultValue: "Visible");

            migrationBuilder.DropColumn(
                name: "IsHidden",
                table: "Reviews");

            migrationBuilder.AddColumn<Guid>(
                name: "OrderId",
                table: "Reviews",
                type: "uuid",
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE "Reviews" r SET "OrderId" = (
                    SELECT o."Id" FROM "Orders" o
                    WHERE o."UserId" = r."UserId"
                      AND o."Status" = 'Completed'
                      AND EXISTS (SELECT 1 FROM "OrderItems" i WHERE i."OrderId" = o."Id" AND i."BookId" = r."BookId")
                    ORDER BY o."UpdatedAt" DESC, o."Id" DESC
                    LIMIT 1);
                """);

            // Nếu còn dòng NULL (dữ liệu sai lệch) thì câu lệnh này lỗi và cả migration rollback, không âm thầm gán đơn giả.
            migrationBuilder.AlterColumn<Guid>(
                name: "OrderId",
                table: "Reviews",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Reviews_OrderId",
                table: "Reviews",
                column: "OrderId");

            migrationBuilder.AddForeignKey(
                name: "FK_Reviews_Orders_OrderId",
                table: "Reviews",
                column: "OrderId",
                principalTable: "Orders",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Reviews_Orders_OrderId",
                table: "Reviews");

            migrationBuilder.DropIndex(
                name: "IX_Reviews_OrderId",
                table: "Reviews");

            migrationBuilder.DropColumn(
                name: "OrderId",
                table: "Reviews");

            migrationBuilder.AddColumn<bool>(
                name: "IsHidden",
                table: "Reviews",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.Sql("""
                UPDATE "Reviews" SET "IsHidden" = ("Status" = 'Hidden');
                """);

            migrationBuilder.DropColumn(
                name: "Status",
                table: "Reviews");

            migrationBuilder.DropColumn(
                name: "Title",
                table: "Reviews");

            migrationBuilder.RenameColumn(
                name: "Content",
                table: "Reviews",
                newName: "Comment");
        }
    }
}
