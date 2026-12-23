using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wallet.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Guarda o hash da senha de cada conta. Contas que já existiam ficam com hash vazio e não conseguem
    /// entrar (nenhuma senha é válida para elas). Ambiente de desenvolvimento: basta recriar o banco.
    /// </summary>
    [DbContext(typeof(WalletDbContext))]
    [Migration("20261217120000_AddAccountPasswordHash")]
    public partial class AddAccountPasswordHash : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "password_hash",
                table: "accounts",
                type: "character varying(255)",
                maxLength: 255,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "password_hash",
                table: "accounts");
        }
    }
}
