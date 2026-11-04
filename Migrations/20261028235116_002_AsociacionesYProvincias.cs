using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Querencia.Migrations
{
    /// <inheritdoc />
    public partial class _002_AsociacionesYProvincias : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Provincia",
                table: "Localidades");

            migrationBuilder.AddColumn<string>(
                name: "TiempoTransito",
                table: "SolicitudesAdopcion",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DetalleAyuda",
                table: "Publicaciones",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "FechaLimite",
                table: "Publicaciones",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MontoObjetivo",
                table: "Publicaciones",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MontoRecaudado",
                table: "Publicaciones",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Tipo",
                table: "Publicaciones",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "ProvinciaId",
                table: "Localidades",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "EsAsociacion",
                table: "AspNetUsers",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "EsTransito",
                table: "Adopciones",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "Asociaciones",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UsuarioId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Nombre = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Responsable = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Cuit = table.Column<string>(type: "nvarchar(11)", maxLength: 11, nullable: false),
                    Descripcion = table.Column<string>(type: "nvarchar(1500)", maxLength: 1500, nullable: false),
                    LocalidadId = table.Column<int>(type: "int", nullable: false),
                    Telefono = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    EmailContacto = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    SitioWeb = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    Instagram = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    LogoRuta = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    DocumentacionRuta = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    Estado = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    MotivoRechazo = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    VerificadaPorId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    FechaVerificacion = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AliasDonacion = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    CbuCvu = table.Column<string>(type: "nvarchar(22)", maxLength: 22, nullable: true),
                    TitularCuenta = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    LinkMercadoPago = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    LinkCafecito = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    MensajeDonacion = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreadoPorId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    CreadoEn = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ModificadoPorId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Asociaciones", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Asociaciones_AspNetUsers_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Asociaciones_AspNetUsers_VerificadaPorId",
                        column: x => x.VerificadaPorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Asociaciones_Localidades_LocalidadId",
                        column: x => x.LocalidadId,
                        principalTable: "Localidades",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Provincias",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Nombre = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Provincias", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Publicaciones_Tipo",
                table: "Publicaciones",
                column: "Tipo");

            migrationBuilder.CreateIndex(
                name: "IX_Localidades_ProvinciaId_Nombre",
                table: "Localidades",
                columns: new[] { "ProvinciaId", "Nombre" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Asociaciones_Cuit",
                table: "Asociaciones",
                column: "Cuit",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Asociaciones_Estado",
                table: "Asociaciones",
                column: "Estado");

            migrationBuilder.CreateIndex(
                name: "IX_Asociaciones_LocalidadId",
                table: "Asociaciones",
                column: "LocalidadId");

            migrationBuilder.CreateIndex(
                name: "IX_Asociaciones_UsuarioId",
                table: "Asociaciones",
                column: "UsuarioId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Asociaciones_VerificadaPorId",
                table: "Asociaciones",
                column: "VerificadaPorId");

            migrationBuilder.CreateIndex(
                name: "IX_Provincias_Nombre",
                table: "Provincias",
                column: "Nombre",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Localidades_Provincias_ProvinciaId",
                table: "Localidades",
                column: "ProvinciaId",
                principalTable: "Provincias",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Localidades_Provincias_ProvinciaId",
                table: "Localidades");

            migrationBuilder.DropTable(
                name: "Asociaciones");

            migrationBuilder.DropTable(
                name: "Provincias");

            migrationBuilder.DropIndex(
                name: "IX_Publicaciones_Tipo",
                table: "Publicaciones");

            migrationBuilder.DropIndex(
                name: "IX_Localidades_ProvinciaId_Nombre",
                table: "Localidades");

            migrationBuilder.DropColumn(
                name: "TiempoTransito",
                table: "SolicitudesAdopcion");

            migrationBuilder.DropColumn(
                name: "DetalleAyuda",
                table: "Publicaciones");

            migrationBuilder.DropColumn(
                name: "FechaLimite",
                table: "Publicaciones");

            migrationBuilder.DropColumn(
                name: "MontoObjetivo",
                table: "Publicaciones");

            migrationBuilder.DropColumn(
                name: "MontoRecaudado",
                table: "Publicaciones");

            migrationBuilder.DropColumn(
                name: "Tipo",
                table: "Publicaciones");

            migrationBuilder.DropColumn(
                name: "ProvinciaId",
                table: "Localidades");

            migrationBuilder.DropColumn(
                name: "EsAsociacion",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "EsTransito",
                table: "Adopciones");

            migrationBuilder.AddColumn<string>(
                name: "Provincia",
                table: "Localidades",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: false,
                defaultValue: "");
        }
    }
}
