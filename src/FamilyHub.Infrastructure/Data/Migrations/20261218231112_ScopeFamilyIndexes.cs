using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FamilyHub.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class ScopeFamilyIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WeeklyMealPlans_FamilyId",
                table: "WeeklyMealPlans");

            migrationBuilder.DropIndex(
                name: "IX_WeeklyMealPlans_Year_CalendarWeek",
                table: "WeeklyMealPlans");

            migrationBuilder.DropIndex(
                name: "IX_SideDishes_FamilyId",
                table: "SideDishes");

            migrationBuilder.DropIndex(
                name: "IX_SideDishes_Name",
                table: "SideDishes");

            migrationBuilder.DropIndex(
                name: "IX_ShoppingLists_FamilyId",
                table: "ShoppingLists");

            migrationBuilder.DropIndex(
                name: "IX_ShoppingLists_Year_CalendarWeek",
                table: "ShoppingLists");

            migrationBuilder.DropIndex(
                name: "IX_Meals_FamilyId",
                table: "Meals");

            migrationBuilder.DropIndex(
                name: "IX_Meals_Name",
                table: "Meals");

            migrationBuilder.DropIndex(
                name: "IX_MealComponents_FamilyId",
                table: "MealComponents");

            migrationBuilder.DropIndex(
                name: "IX_MealComponents_Name",
                table: "MealComponents");

            migrationBuilder.CreateIndex(
                name: "IX_WeeklyMealPlans_FamilyId_Year_CalendarWeek",
                table: "WeeklyMealPlans",
                columns: new[] { "FamilyId", "Year", "CalendarWeek" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SideDishes_FamilyId_Name",
                table: "SideDishes",
                columns: new[] { "FamilyId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ShoppingLists_FamilyId_Year_CalendarWeek",
                table: "ShoppingLists",
                columns: new[] { "FamilyId", "Year", "CalendarWeek" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Meals_FamilyId_Name",
                table: "Meals",
                columns: new[] { "FamilyId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MealComponents_FamilyId_Name",
                table: "MealComponents",
                columns: new[] { "FamilyId", "Name" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WeeklyMealPlans_FamilyId_Year_CalendarWeek",
                table: "WeeklyMealPlans");

            migrationBuilder.DropIndex(
                name: "IX_SideDishes_FamilyId_Name",
                table: "SideDishes");

            migrationBuilder.DropIndex(
                name: "IX_ShoppingLists_FamilyId_Year_CalendarWeek",
                table: "ShoppingLists");

            migrationBuilder.DropIndex(
                name: "IX_Meals_FamilyId_Name",
                table: "Meals");

            migrationBuilder.DropIndex(
                name: "IX_MealComponents_FamilyId_Name",
                table: "MealComponents");

            migrationBuilder.CreateIndex(
                name: "IX_WeeklyMealPlans_FamilyId",
                table: "WeeklyMealPlans",
                column: "FamilyId");

            migrationBuilder.CreateIndex(
                name: "IX_WeeklyMealPlans_Year_CalendarWeek",
                table: "WeeklyMealPlans",
                columns: new[] { "Year", "CalendarWeek" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SideDishes_FamilyId",
                table: "SideDishes",
                column: "FamilyId");

            migrationBuilder.CreateIndex(
                name: "IX_SideDishes_Name",
                table: "SideDishes",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ShoppingLists_FamilyId",
                table: "ShoppingLists",
                column: "FamilyId");

            migrationBuilder.CreateIndex(
                name: "IX_ShoppingLists_Year_CalendarWeek",
                table: "ShoppingLists",
                columns: new[] { "Year", "CalendarWeek" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Meals_FamilyId",
                table: "Meals",
                column: "FamilyId");

            migrationBuilder.CreateIndex(
                name: "IX_Meals_Name",
                table: "Meals",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MealComponents_FamilyId",
                table: "MealComponents",
                column: "FamilyId");

            migrationBuilder.CreateIndex(
                name: "IX_MealComponents_Name",
                table: "MealComponents",
                column: "Name",
                unique: true);
        }
    }
}
