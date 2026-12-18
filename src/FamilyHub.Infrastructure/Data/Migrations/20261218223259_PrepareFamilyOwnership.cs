using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FamilyHub.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class PrepareFamilyOwnership : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "FamilyId",
                table: "WeeklyMealPlans",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "FamilyId",
                table: "SideDishes",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "FamilyId",
                table: "ShoppingLists",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "FamilyId",
                table: "Meals",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "FamilyId",
                table: "MealComponents",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_WeeklyMealPlans_FamilyId",
                table: "WeeklyMealPlans",
                column: "FamilyId");

            migrationBuilder.CreateIndex(
                name: "IX_SideDishes_FamilyId",
                table: "SideDishes",
                column: "FamilyId");

            migrationBuilder.CreateIndex(
                name: "IX_ShoppingLists_FamilyId",
                table: "ShoppingLists",
                column: "FamilyId");

            migrationBuilder.CreateIndex(
                name: "IX_Meals_FamilyId",
                table: "Meals",
                column: "FamilyId");

            migrationBuilder.CreateIndex(
                name: "IX_MealComponents_FamilyId",
                table: "MealComponents",
                column: "FamilyId");

            migrationBuilder.AddForeignKey(
                name: "FK_MealComponents_Families_FamilyId",
                table: "MealComponents",
                column: "FamilyId",
                principalTable: "Families",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Meals_Families_FamilyId",
                table: "Meals",
                column: "FamilyId",
                principalTable: "Families",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ShoppingLists_Families_FamilyId",
                table: "ShoppingLists",
                column: "FamilyId",
                principalTable: "Families",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SideDishes_Families_FamilyId",
                table: "SideDishes",
                column: "FamilyId",
                principalTable: "Families",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WeeklyMealPlans_Families_FamilyId",
                table: "WeeklyMealPlans",
                column: "FamilyId",
                principalTable: "Families",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MealComponents_Families_FamilyId",
                table: "MealComponents");

            migrationBuilder.DropForeignKey(
                name: "FK_Meals_Families_FamilyId",
                table: "Meals");

            migrationBuilder.DropForeignKey(
                name: "FK_ShoppingLists_Families_FamilyId",
                table: "ShoppingLists");

            migrationBuilder.DropForeignKey(
                name: "FK_SideDishes_Families_FamilyId",
                table: "SideDishes");

            migrationBuilder.DropForeignKey(
                name: "FK_WeeklyMealPlans_Families_FamilyId",
                table: "WeeklyMealPlans");

            migrationBuilder.DropIndex(
                name: "IX_WeeklyMealPlans_FamilyId",
                table: "WeeklyMealPlans");

            migrationBuilder.DropIndex(
                name: "IX_SideDishes_FamilyId",
                table: "SideDishes");

            migrationBuilder.DropIndex(
                name: "IX_ShoppingLists_FamilyId",
                table: "ShoppingLists");

            migrationBuilder.DropIndex(
                name: "IX_Meals_FamilyId",
                table: "Meals");

            migrationBuilder.DropIndex(
                name: "IX_MealComponents_FamilyId",
                table: "MealComponents");

            migrationBuilder.DropColumn(
                name: "FamilyId",
                table: "WeeklyMealPlans");

            migrationBuilder.DropColumn(
                name: "FamilyId",
                table: "SideDishes");

            migrationBuilder.DropColumn(
                name: "FamilyId",
                table: "ShoppingLists");

            migrationBuilder.DropColumn(
                name: "FamilyId",
                table: "Meals");

            migrationBuilder.DropColumn(
                name: "FamilyId",
                table: "MealComponents");
        }
    }
}
