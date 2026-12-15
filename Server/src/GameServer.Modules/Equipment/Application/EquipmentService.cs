using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;

namespace TranKyLoanThe.GameServer.Modules.Equipment;

public sealed class EquipmentService(SqliteAssetRepository assets, AssetCatalog catalog, ConfigCatalog unlocks)
{
    // HeroArmSlotGroup checks node 3 for ordinary arms. Types 5–9 have separate gates and bags.
    public EquipmentResult Change(string account, ChangeEquipment request)
    {
        if (request.Equip is null || request.EquipmentId<1 || request.EquipmentRevision<1 ||
            request.HeroId<1 || request.Slot is <1 or >6 ||
            request.FromSlot is <1 or >6 || request.FromSlot==request.Slot ||
            request.ReplaceId is <1 || request.ReplaceRevision is <1 ||
            request.ReplaceId==request.EquipmentId || request.ReplaceId.HasValue!=request.ReplaceRevision.HasValue ||
            (request.Equip==false && (request.FromSlot!=null || request.ReplaceId!=null)))
            throw new GameFault(400,"invalid_equipment");
        var policy = catalog.Equipment();
        return assets.ChangeGear(account,request,policy.Revision,policy.Types,unlocks.FindUnlock(3));
    }
}
