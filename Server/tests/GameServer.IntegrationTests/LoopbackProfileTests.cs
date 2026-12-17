using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace TranKyLoanThe.GameServer.Tests.IntegrationTests;

public class LoopbackProfileTests
{
    [Fact]
    public async Task LocalHttpProfileAndFormationUseTheAuthenticatedAccount()
    {
        string? address = Environment.GetEnvironmentVariable("TRANKY_TEST_URL");
        Assert.True(Uri.TryCreate(address, UriKind.Absolute, out var uri)
            && uri.Scheme == "http" && uri.Host == "127.0.0.1",
            "Start a dedicated LocalDev HTTP fixture and set TRANKY_TEST_URL to its IPv4 loopback address.");

        using var http = new HttpClient(new HttpClientHandler { UseProxy = false })
            { BaseAddress = uri!, Timeout = TimeSpan.FromSeconds(5) };
        string username = "test_" + Guid.NewGuid().ToString("N")[..12];
        string password = Guid.NewGuid().ToString("N");
        const string fashionPath="api/local-dev/v1/profile/fashion";
        var fashion=new {fashionId=8,slot="visual",revision=1,catalogRevision=new string('d',64)};
        const string bookPath="api/local-dev/v1/profile/bright-book";
        var book=new {bookId=1,slotId=1004,fashionId=9,sourceSlotId=0,revision=1,catalogRevision=new string('d',64)};
        const string strengthPath="api/local-dev/v1/profile/fashion/strength";
        const string executionPath="api/local-dev/v1/profile/execution";
        const string shopPath="api/local-dev/v1/shop/execution";
        using var guestShop=await http.GetAsync(shopPath);
        Assert.Equal(HttpStatusCode.Unauthorized,guestShop.StatusCode);
        using var guestExecution=await http.PostAsync(executionPath,null);
        Assert.Equal(HttpStatusCode.Unauthorized,guestExecution.StatusCode);
        using var guestPrice=await http.GetAsync(strengthPath+"?fashionId=9");
        Assert.Equal(HttpStatusCode.Unauthorized,guestPrice.StatusCode);
        using var guestRaise=await http.PostAsJsonAsync(strengthPath,new {});
        Assert.Equal(HttpStatusCode.Unauthorized,guestRaise.StatusCode);
        using var guestBook=await http.PutAsJsonAsync(bookPath,book);
        Assert.Equal(HttpStatusCode.Unauthorized,guestBook.StatusCode);
        using var guestLook=await http.PutAsJsonAsync(fashionPath,fashion);
        Assert.Equal(HttpStatusCode.Unauthorized,guestLook.StatusCode);
        using var challenge = await http.GetAsync("api/local-dev/v1/profile");
        Assert.Equal(HttpStatusCode.Unauthorized, challenge.StatusCode);
        using var guestGrowth = await http.GetAsync("api/local-dev/v1/growth");
        using var guestClaim = await http.PostAsJsonAsync("api/local-dev/v1/growth/claim", new {level=1});
        Assert.Equal(HttpStatusCode.Unauthorized,guestGrowth.StatusCode);
        using var guestCampaign=await http.GetAsync("api/local-dev/v1/campaign");
        using var guestDraw=await http.GetAsync("api/local-dev/v1/recruitment");
        Assert.Equal(HttpStatusCode.Unauthorized,guestDraw.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,guestCampaign.StatusCode);
        const string history="api/local-dev/v1/campaign/victories/100206";
        const string opponents="api/local-dev/v1/campaign/opponents/100206";
        const string deployment="api/local-dev/v1/campaign/deployment/100206";
        using var guestDeployment=await http.GetAsync(deployment);
        Assert.Equal(HttpStatusCode.Unauthorized,guestDeployment.StatusCode);
        using var guestTeam=await http.GetAsync(opponents);
        Assert.Equal(HttpStatusCode.Unauthorized,guestTeam.StatusCode);
        string replay="api/local-dev/v1/campaign/replays/"+Guid.NewGuid();
        using var guestReplay=await http.GetAsync(replay);
        Assert.Equal(HttpStatusCode.Unauthorized,guestReplay.StatusCode);
        using var guestHistory=await http.GetAsync(history);
        Assert.Equal(HttpStatusCode.Unauthorized,guestHistory.StatusCode);
        using var guestBox=await http.PostAsJsonAsync("api/local-dev/v1/campaign/claim",new {chapters=3});
        Assert.Equal(HttpStatusCode.Unauthorized,guestBox.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,guestClaim.StatusCode);
        using var signup = await http.PostAsJsonAsync("api/accounts", new { username, password });
        Assert.Equal(HttpStatusCode.Created, signup.StatusCode);
        using var auth = await http.PostAsJsonAsync("api/sessions", new { username, password });
        auth.EnsureSuccessStatusCode();
        var login = await auth.Content.ReadFromJsonAsync<JsonElement>();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.GetProperty("token").GetString());
        using var noShop=await http.GetAsync(shopPath);
        Assert.Equal(HttpStatusCode.ServiceUnavailable,noShop.StatusCode);
        Assert.Equal("shop_unverified",(await noShop.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error").GetString());
        using var noPurchase=await http.PostAsync(shopPath,null);
        Assert.Equal(HttpStatusCode.MethodNotAllowed,noPurchase.StatusCode);

        using var incomplete=await http.PutAsJsonAsync(bookPath,new {book.bookId,book.slotId,book.revision,book.catalogRevision});
        Assert.Equal(HttpStatusCode.BadRequest,incomplete.StatusCode);
        using var noBook=await http.PutAsJsonAsync(bookPath,book);
        Assert.Equal(HttpStatusCode.Conflict,noBook.StatusCode);
        using var missingConfig=await http.PutAsJsonAsync(fashionPath,fashion);
        Assert.Equal(HttpStatusCode.Conflict,missingConfig.StatusCode);
        using var invalidSlot=await http.PutAsJsonAsync(fashionPath,fashion with {slot="both"});
        Assert.Equal(HttpStatusCode.BadRequest,invalidSlot.StatusCode);
        var empty = await http.GetFromJsonAsync<JsonElement>("api/local-dev/v1/profile");
        Assert.Equal("missing", empty.GetProperty("status").GetString());
        using var noBag = await http.GetAsync("api/local-dev/v1/inventory/bag");
        Assert.Equal(HttpStatusCode.NotFound, noBag.StatusCode);
        using var noCampaign=await http.GetAsync("api/local-dev/v1/campaign");
        using var noRoleTeam=await http.GetAsync(opponents);
        Assert.Equal(HttpStatusCode.NotFound,noRoleTeam.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,noCampaign.StatusCode);
        using var create = await http.PostAsJsonAsync("api/local-dev/v1/profile", new { templateId = 1, name = username[5..11] });
        create.EnsureSuccessStatusCode();
        var source = await create.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(source.TryGetProperty("execution_tick",out _));
        using var noExecution=await http.PostAsync(executionPath,null);
        Assert.Equal(HttpStatusCode.Conflict,noExecution.StatusCode);
        Assert.Equal("execution_unavailable",(await noExecution.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error").GetString());
        using var noOutfit=await http.GetAsync(strengthPath+"?fashionId=9");
        Assert.Equal(HttpStatusCode.Conflict,noOutfit.StatusCode);
        using var badRaise=await http.PostAsJsonAsync(strengthPath,new {fashionId=9,level=1});
        Assert.Equal(HttpStatusCode.BadRequest,badRaise.StatusCode);
        Assert.Equal(JsonValueKind.Null, source.GetProperty("formation_slot").ValueKind);
        Assert.Empty(source.GetProperty("owned_frames").EnumerateArray());
        Assert.Empty(source.GetProperty("townHeroes").EnumerateArray());
        var campaign=await http.GetFromJsonAsync<JsonElement>("api/local-dev/v1/campaign");
        Assert.Equal("campaign_unverified",campaign.GetProperty("status").GetString());
        using var noDeployment=await http.GetAsync(deployment);
        Assert.Equal(HttpStatusCode.Conflict,noDeployment.StatusCode);
        using var postDeployment=await http.PostAsync(deployment,null);
        Assert.Equal(HttpStatusCode.MethodNotAllowed,postDeployment.StatusCode);
        using var noTeam=await http.GetAsync(opponents);
        Assert.Equal(HttpStatusCode.Conflict,noTeam.StatusCode);
        Assert.Equal(JsonValueKind.Null,campaign.GetProperty("completed").ValueKind);
        Assert.Empty(campaign.GetProperty("chapters").EnumerateArray());
        Assert.Empty((await http.GetFromJsonAsync<JsonElement>(history)).EnumerateArray());
        using var noRecording=await http.GetAsync(replay);
        Assert.Equal(HttpStatusCode.NotFound,noRecording.StatusCode);
        Assert.Equal("replay_unavailable",(await noRecording.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error").GetString());
        using var submitted=await http.PostAsJsonAsync(replay,new {result=50});
        Assert.Equal(HttpStatusCode.MethodNotAllowed,submitted.StatusCode);
        using var verdict=await http.PostAsJsonAsync(history,new {stars=3,passed=1});
        Assert.Equal(HttpStatusCode.MethodNotAllowed,verdict.StatusCode);
        var box=new {chapters=3,revision=1,claimRevision=new string('a',64),requestId=Guid.NewGuid()};
        using var unreviewedBox=await http.PostAsJsonAsync("api/local-dev/v1/campaign/claim",box);
        Assert.Equal(HttpStatusCode.Conflict,unreviewedBox.StatusCode);
        using var injectedBox=await http.PostAsJsonAsync("api/local-dev/v1/campaign/claim",
            new {box.chapters,box.revision,box.claimRevision,box.requestId,itemId=20001});
        Assert.Equal(HttpStatusCode.BadRequest,injectedBox.StatusCode);
        using var injected = await http.PostAsJsonAsync("api/local-dev/v1/growth/claim",
            new {level=1,revision=1,configRevision=box.claimRevision,reward=new[]{new {type=2,amount=100}}});
        Assert.Equal(HttpStatusCode.BadRequest,injected.StatusCode);
        using var injectedUse=await http.PostAsJsonAsync("api/local-dev/v1/inventory/use",
            new {templateId=20001,count=1,revision=1,configRevision=box.claimRevision,box.requestId,heroId=500});
        Assert.Equal(HttpStatusCode.BadRequest,injectedUse.StatusCode);
        using var tamperedSale=await http.PostAsJsonAsync("api/local-dev/v1/inventory/sell",
            new {stacks=new[]{new {templateId=10010,quantity=1,unitPrice=900}},revision=1,configRevision=box.claimRevision,box.requestId});
        Assert.Equal(HttpStatusCode.BadRequest,tamperedSale.StatusCode);
        using var noPrices=await http.PostAsJsonAsync("api/local-dev/v1/inventory/sell",
            new {stacks=new[]{new {templateId=10010,quantity=1}},revision=1,configRevision=box.claimRevision,box.requestId});
        Assert.Equal(HttpStatusCode.Conflict,noPrices.StatusCode);
        Assert.Contains("sale_unverified",await noPrices.Content.ReadAsStringAsync());
        using var injectedBoxes=await http.PostAsJsonAsync("api/local-dev/v1/inventory/open-boxes",
            new {stacks=new[]{new {templateId=20001,quantity=1}},revision=1,configRevision=box.claimRevision,box.requestId,reward=10});
        Assert.Equal(HttpStatusCode.BadRequest,injectedBoxes.StatusCode);
        using var noBoxes=await http.PostAsJsonAsync("api/local-dev/v1/inventory/open-boxes",
            new {stacks=new[]{new {templateId=20001,quantity=1}},revision=1,configRevision=box.claimRevision,box.requestId});
        Assert.Equal(HttpStatusCode.Conflict,noBoxes.StatusCode);
        Assert.Contains("boxes_unverified",await noBoxes.Content.ReadAsStringAsync());
        using var missingId = await http.PutAsJsonAsync("api/local-dev/v1/profile/head-frame", new { revision = 1 });
        Assert.Equal(HttpStatusCode.BadRequest, missingId.StatusCode);
        using var locked = await http.PutAsJsonAsync("api/local-dev/v1/profile/head-frame", new { frameId = 88, revision = 1 });
        Assert.Equal(HttpStatusCode.Conflict, locked.StatusCode);
        using var cleared = await http.PutAsJsonAsync("api/local-dev/v1/profile/head-frame", new { frameId = 0, revision = 1 });
        cleared.EnsureSuccessStatusCode();
        Assert.Equal(1, (await cleared.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("revision").GetInt64());
        var roster = await http.GetFromJsonAsync<JsonElement>("api/local-dev/v1/roster");
        var starter = Assert.Single(roster.GetProperty("heroes").EnumerateArray());
        Assert.True(starter.GetProperty("isMain").GetBoolean());
        Assert.Equal(1, starter.GetProperty("prototypeId").GetInt32());
        Assert.Equal(0, starter.GetProperty("evolveStep").GetInt32());
        Assert.Equal(JsonValueKind.Null,starter.GetProperty("slot").ValueKind);
        using var foreign = await http.PutAsJsonAsync("api/local-dev/v1/formation", new
            { slot = 1, revision = 1, heroId = starter.GetProperty("id").GetInt64() + 10000 });
        Assert.Equal(HttpStatusCode.NotFound,foreign.StatusCode);

        var wallet = await http.GetFromJsonAsync<JsonElement>("api/local-dev/v1/wallet");
        Assert.Equal(100,wallet.GetProperty("balances").GetProperty("execution").GetInt32());
        var inventory = await http.GetFromJsonAsync<JsonElement>("api/local-dev/v1/inventory");
        Assert.Empty(inventory.GetProperty("items").EnumerateArray());
        var bag = await http.GetFromJsonAsync<JsonElement>("api/local-dev/v1/inventory/bag");
        Assert.Empty(bag.GetProperty("items").EnumerateArray());
        Assert.Equal(64, bag.GetProperty("configRevision").GetString()!.Length);
        var slots = await http.GetFromJsonAsync<JsonElement>("api/local-dev/v1/formation/slots");
        Assert.Equal(6,slots.GetProperty("slots").GetArrayLength());
        var schedule=slots.GetProperty("configRevision").GetString();
        Assert.Equal(64,schedule!.Length);
        foreach (var response in new[] {
            await http.PutAsJsonAsync("api/local-dev/v1/formation/slots/2",
                new {heroId=11,revision=1,configRevision="obsolete"}),
            await http.PostAsJsonAsync("api/local-dev/v1/formation/swap",
                new {firstSlot=2,secondSlot=3,firstHeroId=11,secondHeroId=13,revision=1,configRevision="obsolete"}) })
        {
            using (response)
            {
                Assert.Equal(HttpStatusCode.Conflict,response.StatusCode);
                Assert.Equal("catalog_changed",(await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error").GetString());
            }
        }
        Assert.True(slots.GetProperty("canReplace").GetBoolean());
        Assert.True(slots.GetProperty("slots")[1].GetProperty("unlocked").GetBoolean());
        Assert.False(slots.GetProperty("slots")[2].GetProperty("unlocked").GetBoolean());
        using var blockedSwap = await http.PostAsJsonAsync("api/local-dev/v1/formation/swap",
            new { firstSlot = 2, secondSlot = 3, firstHeroId = 11, secondHeroId = 13, revision = 1 });
        Assert.Equal(HttpStatusCode.Conflict,blockedSwap.StatusCode);
        Assert.Equal("slot_locked",(await blockedSwap.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error").GetString());

        using var save = await http.PutAsJsonAsync("api/local-dev/v1/formation", new { slot = 1, revision = 1 });
        save.EnsureSuccessStatusCode();
        var loaded = await http.GetFromJsonAsync<JsonElement>("api/local-dev/v1/profile");
        Assert.Equal(source.GetProperty("uid").GetInt64(), loaded.GetProperty("uid").GetInt64());
        Assert.Equal(1, loaded.GetProperty("formation_slot").GetInt32());
        Assert.Equal(2, loaded.GetProperty("revision").GetInt64());
        var snapshot = await http.GetFromJsonAsync<JsonElement>("api/local-dev/v1/formation/snapshot");
        Assert.Equal(64, snapshot.GetProperty("configRevision").GetString()!.Length);
        Assert.Equal(loaded.GetProperty("revision").GetInt64(), snapshot.GetProperty("profile").GetProperty("revision").GetInt64());
        Assert.Empty(snapshot.GetProperty("profile").GetProperty("townHeroes").EnumerateArray());
        var board = snapshot.GetProperty("formation");
        Assert.Equal(schedule,snapshot.GetProperty("configRevision").GetString());
        Assert.Equal(schedule,board.GetProperty("configRevision").GetString());
        Assert.Equal(JsonValueKind.Null,board.GetProperty("lineup").ValueKind);
        using var unavailable=await http.PostAsJsonAsync("api/local-dev/v1/formation/lineup",
            new {requestId=Guid.NewGuid(),revision=2,configRevision=schedule,heroes=new long[]{1,0,0,0,0,0}});
        Assert.Equal(HttpStatusCode.ServiceUnavailable,unavailable.StatusCode);
        Assert.Equal("arrangement_unverified",(await unavailable.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error").GetString());
        Assert.Equal(2, board.GetProperty("revision").GetInt64());
        Assert.Equal(6, board.GetProperty("slots").GetArrayLength());
        Assert.Equal(30,board.GetProperty("dischargeLevel").GetInt32());
        var owned = await http.GetFromJsonAsync<JsonElement>("api/local-dev/v1/inventory/owned");
        using var unavailableDraw=await http.GetAsync("api/local-dev/v1/recruitment");
        Assert.Equal(HttpStatusCode.ServiceUnavailable,unavailableDraw.StatusCode);
        Assert.Equal("recruitment_unverified",(await unavailableDraw.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error").GetString());
        Assert.Equal(2,owned.GetProperty("revision").GetInt64());
        Assert.Empty(owned.GetProperty("equipment").EnumerateArray());
        using var badRecipe = await http.PostAsJsonAsync("api/local-dev/v1/inventory/compose",
            new { templateId=50001,count=1,revision=2,configRevision=new string('a',64),requestId=Guid.NewGuid() });
        Assert.Equal(HttpStatusCode.Conflict,badRecipe.StatusCode);
        using var lockedRemoval = await http.PostAsJsonAsync("api/local-dev/v1/formation/remove",
            new { slot=2,heroId=42,revision=2,requestId=Guid.NewGuid() });
        Assert.Equal("discharge_level_limit",(await lockedRemoval.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error").GetString());
        using var mainLevel = await http.GetAsync("api/local-dev/v1/roster/level-check?heroId=" + starter.GetProperty("id").GetInt64());
        using var evolution = await http.GetAsync("api/local-dev/v1/roster/evolution?heroId=" + starter.GetProperty("id").GetInt64());
        Assert.Equal(HttpStatusCode.ServiceUnavailable,evolution.StatusCode);
        Assert.Equal("evolution_unverified",(await evolution.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error").GetString());
        var materials=await http.GetFromJsonAsync<JsonElement>("api/local-dev/v1/roster/materials?heroId="+starter.GetProperty("id").GetInt64());
        Assert.Equal(starter.GetProperty("id").GetInt64().ToString(),materials.GetProperty("heroId").GetString());
        Assert.False(materials.TryGetProperty("configRevision",out _));
        Assert.False(materials.TryGetProperty("offers",out _));
        Assert.Equal("0",Assert.Single(materials.GetProperty("heroes").EnumerateObject()).Value.GetProperty("held").GetString());
        using var invalidEvolve = await http.PostAsJsonAsync("api/local-dev/v1/roster/evolution",new {heroId=0});
        Assert.Equal(HttpStatusCode.BadRequest,invalidEvolve.StatusCode);
        Assert.Equal("main_hero",(await mainLevel.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error").GetString());
        var hero = Assert.Single(snapshot.GetProperty("roster").GetProperty("heroes").EnumerateArray());
        Assert.Equal(hero.GetProperty("id").GetInt64(), board.GetProperty("slots")[0].GetProperty("heroId").GetInt64());
        roster = await http.GetFromJsonAsync<JsonElement>("api/local-dev/v1/roster");
        Assert.Equal(1,Assert.Single(roster.GetProperty("heroes").EnumerateArray()).GetProperty("slot").GetInt32());
        using var prototype = await http.GetAsync("api/roster");
        Assert.Equal(HttpStatusCode.NotFound, prototype.StatusCode);
    }
}
