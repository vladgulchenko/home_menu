using HomeMenu.Core;
using HomeMenu.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

namespace HomeMenu.Tests;

public sealed class RoleTests
{
    private static async Task LoginAsUser(TestDatabase db)
    {
        db.Service.Logout();
        Assert.False(db.Session.CanEditCatalog);
        await db.Service.RegisterAsync("member", "Анна", "member-test", "member-test");
        await db.Service.LoginAsync("member", "member-test");
    }

    [Fact]
    public async Task FirstAccountIsAdminAndRolesSurviveLogin()
    {
        await using var db = new TestDatabase();
        await db.Initialize();
        Assert.Equal(UserRole.Administrator, db.Session.Require().Role);
        Assert.True(db.Session.CanEditCatalog);
        await LoginAsUser(db);
        Assert.Equal(UserRole.User, db.Session.Require().Role);
        Assert.False(db.Session.CanEditCatalog);
        await db.Service.LoginAsync("test.user", "test-pass-2026");
        Assert.True(db.Session.CanEditCatalog);
    }

    [Fact]
    public async Task MemberReadsButCannotWriteEitherCatalog()
    {
        await using var db = new TestDatabase();
        await db.Initialize();
        var svc = db.Service;
        var id = await svc.SaveProductAsync(new Product { Name = "Груша", Category = "Фрукты", PricePer100g = 1 });
        var rid = await svc.SaveRecipeAsync(new Recipe { Name = "Груша дольками", CookingMinutes = 2,
            Instructions = "Нарезать", Ingredients = [new Ingredient { ProductId = id, QuantityGrams = 100 }] });
        await LoginAsUser(db);
        var p = (await svc.SearchProductsAsync()).Single(x => x.Id == id);
        var r = (await svc.SearchRecipesAsync()).Single(x => x.Id == rid);
        p.PricePer100g = 2;
        r.CookingMinutes = 3;
        async Task Denied(Func<Task> action)
        {
            var error = await Assert.ThrowsAsync<BusinessException>(action);
            Assert.Contains("только администратор", error.Message);
        }
        await Denied(() => svc.SaveProductAsync(p));
        await Denied(() => svc.SaveRecipeAsync(r));
        await Denied(() => svc.DeleteRecipeAsync(rid));
        await Denied(() => svc.DeleteProductAsync(id));
        p.Id = 0; p.Name = "Другой фрукт";
        r.Id = 0; r.Name = "Другой рецепт";
        await Denied(() => svc.SaveProductAsync(p));
        await Denied(() => svc.SaveRecipeAsync(r));
        Assert.Empty(await svc.SearchProductsAsync(p.Name));
        Assert.Empty(await svc.SearchRecipesAsync(r.Name));
        Assert.Equal(1m, (await svc.SearchProductsAsync()).Single(x => x.Id == id).PricePer100g);
        Assert.Equal(2, (await svc.SearchRecipesAsync()).Single(x => x.Id == rid).CookingMinutes);
    }

    [Fact]
    public async Task AdminCannotReadMembersPantryOrPlan()
    {
        await using var db = new TestDatabase();
        await db.Initialize();
        await LoginAsUser(db);
        var svc = db.Service;
        await svc.SaveProfileAsync(new(Sex.Female, 22, 168, 60, ActivityLevel.Moderate, 150));
        var p = (await svc.SearchProductsAsync()).First();
        var lotId = await svc.SaveLotAsync(0, p.Id, 300, null);
        var plan = await db.Generate();
        Assert.Equal(21, plan.Meals.Count);
        Assert.Single(await svc.GetPantryAsync());
        await svc.LoginAsync("test.user", "test-pass-2026");
        Assert.Empty(await svc.GetPantryAsync());
        Assert.Null(await svc.GetWeekAsync(plan.WeekStart));
        await Assert.ThrowsAsync<BusinessException>(() => svc.DeleteLotAsync(lotId));
        await Assert.ThrowsAsync<BusinessException>(() => svc.BuildShoppingAsync(plan.Id));
    }

    [Fact]
    public async Task UpgradePreservesAccountsAndPromotesOnlyOldest()
    {
        await using var db = new TestDatabase();
        Directory.CreateDirectory(Path.GetDirectoryName(db.Path)!);
        await using var context = db.Runtime.CreateContext();
        await context.GetService<IMigrator>().MigrateAsync("20261028063030_InitialCreate");
        await context.Database.ExecuteSqlRawAsync("""
            INSERT INTO Users (Id,DisplayName,Login,NormalizedLogin,PasswordHash,WeeklyBudgetScaled)
            VALUES (9,'Б','second','SECOND','h2',700000),(4,'А','first','FIRST','h1',600000)
            """);
        await db.Runtime.InitializeAsync();
        await db.Runtime.InitializeAsync();
        var users = await context.Users.OrderBy(u => u.Id).ToListAsync();
        Assert.Equal(2, users.Count);
        Assert.Equal(UserRole.Administrator, users[0].Role);
        Assert.Equal(UserRole.User, users[1].Role);
        Assert.Equal("h1", users[0].PasswordHash);
        Assert.Equal(70m, users[1].WeeklyBudget);
    }
}
