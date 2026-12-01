using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Querencia.Migrations
{
    /// <inheritdoc />
    public partial class _004_HistoriasAuspiciantesContacto : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Publico",
                table: "Seguimientos",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "NovedadesVistasEn",
                table: "Adopciones",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Auspiciantes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Nombre = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Descripcion = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    LogoRuta = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Url = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    Orden = table.Column<int>(type: "int", nullable: false),
                    Activo = table.Column<bool>(type: "bit", nullable: false),
                    Desde = table.Column<DateTime>(type: "date", nullable: true),
                    Hasta = table.Column<DateTime>(type: "date", nullable: true),
                    CreadoPorId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    CreadoEn = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ModificadoPorId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Auspiciantes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MensajesContacto",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Fecha = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Motivo = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Nombre = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Telefono = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    Mensaje = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    ProvinciaId = table.Column<int>(type: "int", nullable: true),
                    LocalidadPedida = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    UsuarioId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    Atendido = table.Column<bool>(type: "bit", nullable: false),
                    AtendidoPorId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    FechaAtencion = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MensajesContacto", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MensajesContacto_AspNetUsers_AtendidoPorId",
                        column: x => x.AtendidoPorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MensajesContacto_AspNetUsers_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MensajesContacto_Provincias_ProvinciaId",
                        column: x => x.ProvinciaId,
                        principalTable: "Provincias",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Seguimientos_Publico_Fecha",
                table: "Seguimientos",
                columns: new[] { "Publico", "Fecha" });

            migrationBuilder.CreateIndex(
                name: "IX_Auspiciantes_Activo_Orden",
                table: "Auspiciantes",
                columns: new[] { "Activo", "Orden" });

            migrationBuilder.CreateIndex(
                name: "IX_MensajesContacto_Atendido_Fecha",
                table: "MensajesContacto",
                columns: new[] { "Atendido", "Fecha" });

            migrationBuilder.CreateIndex(
                name: "IX_MensajesContacto_AtendidoPorId",
                table: "MensajesContacto",
                column: "AtendidoPorId");

            migrationBuilder.CreateIndex(
                name: "IX_MensajesContacto_ProvinciaId",
                table: "MensajesContacto",
                column: "ProvinciaId");

            migrationBuilder.CreateIndex(
                name: "IX_MensajesContacto_UsuarioId",
                table: "MensajesContacto",
                column: "UsuarioId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Auspiciantes");

            migrationBuilder.DropTable(
                name: "MensajesContacto");

            migrationBuilder.DropIndex(
                name: "IX_Seguimientos_Publico_Fecha",
                table: "Seguimientos");

            migrationBuilder.DropColumn(
                name: "Publico",
                table: "Seguimientos");

            migrationBuilder.DropColumn(
                name: "NovedadesVistasEn",
                table: "Adopciones");
        }
    }
}
