using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace After5.Infrastructure.Migrations;

public partial class LessonPayments : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable("LessonPayments", table => new
        {
            Id = table.Column<Guid>(type: "uuid", nullable: false),
            RequestId = table.Column<Guid>(type: "uuid", nullable: false),
            AmountPaise = table.Column<long>(type: "bigint", nullable: false),
            Currency = table.Column<string>(type: "text", nullable: false),
            GatewayOrderId = table.Column<string>(type: "text", nullable: true),
            GatewayPaymentId = table.Column<string>(type: "text", nullable: true),
            Status = table.Column<int>(type: "integer", nullable: false),
            Version = table.Column<int>(type: "integer", nullable: false),
            CreatedAtUnix = table.Column<long>(type: "bigint", nullable: false)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_LessonPayments", x => x.Id);
            table.ForeignKey("FK_LessonPayments_Requests_RequestId", x => x.RequestId, "Requests", "Id", onDelete: ReferentialAction.Restrict);
        });
        migrationBuilder.CreateIndex("IX_LessonPayments_RequestId", "LessonPayments", "RequestId", unique: true);
        migrationBuilder.CreateIndex("IX_LessonPayments_GatewayOrderId", "LessonPayments", "GatewayOrderId", unique: true);
        migrationBuilder.CreateIndex("IX_LessonPayments_GatewayPaymentId", "LessonPayments", "GatewayPaymentId", unique: true);
        migrationBuilder.CreateTable("PaymentWebhookEvents", table => new
        {
            Id = table.Column<string>(type: "text", nullable: false),
            ReceivedAtUnix = table.Column<long>(type: "bigint", nullable: false)
        }, constraints: table => table.PrimaryKey("PK_PaymentWebhookEvents", x => x.Id));
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("PaymentWebhookEvents");
        migrationBuilder.DropTable("LessonPayments");
    }
}
