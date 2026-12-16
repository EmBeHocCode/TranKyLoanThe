using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;

namespace TranKyLoanThe.GameServer.Modules.Equipment;

public sealed partial class EquipmentService(SqliteAssetRepository assets, AssetCatalog catalog, ConfigCatalog unlocks)
{
    public ReinforcementQuote Quote(string account,long equipmentId)
    {
        if (equipmentId<1) throw new GameFault(400,"invalid_equipment");
        return assets.ReadReinforcement(account,equipmentId,Evaluator());
    }

    public ReinforcementResult Reinforce(string account,ReinforceEquipment request)
    {
        if (request.EquipmentId<1 || request.EquipmentRevision<1 || request.Mode is not ("single" or "multi") ||
            string.IsNullOrWhiteSpace(request.ConfigRevision) || request.ConfigRevision.Length>256)
            throw new GameFault(400,"invalid_reinforcement");
        return assets.Reinforce(account,request,Evaluator());
    }

    private Func<ReinforcementInputs,ReinforcementQuote> Evaluator()
    {
        var equipment=catalog.Equipment();
        var policy=catalog.Reinforcement();
        var gate=unlocks.FindUnlock(3);
        return input=>
        {
            if (gate is not { NodeId:3,RequiredLevel:>0,RequiredStage:null,RequiredVip:null })
                throw new GameFault(503,"equipment_gate_unverified");
            if (input.CharacterLevel<gate.RequiredLevel) throw new GameFault(409,"equipment_locked");
            if (!equipment.Types.ContainsKey(input.TemplateId)) throw new GameFault(409,"equipment_not_allowed");
            if (policy==null || !policy.Rules.TemplateCurves.TryGetValue(input.TemplateId,out var curve))
                throw new GameFault(503,"reinforcement_unverified");
            var revision=$"{policy.Revision}/{equipment.Revision}/{gate.Revision}";
            var rules=policy.Rules;
            var factor=rules.Factor;
            // UserData.lua divides before multiplying. Preserve the Lua double rounding boundary.
            var limit=(int)Math.Min(Math.Floor(factor[0]/10000d*input.CharacterLevel+factor[1]),factor[2]);
            var fees=rules.Curves[curve];
            int? current=fees.TryGetValue(input.Level,out var fee) ? fee : null;
            var offers=new List<ReinforcementOffer>();
            foreach (var row in rules.Outcomes ?? [])
            {
                if (row.TemplateId!=input.TemplateId || row.Level!=input.Level || row.TargetLevel>limit) continue;
                // ArmProxy charges just the current price on a single critical gain.
                long price=fees[input.Level];
                if (row.Mode=="multi")
                    for (int step=input.Level+1;step<row.TargetLevel;step++) price+=fees[step];
                offers.Add(new(row.Mode,row.TargetLevel,price,input.Copper>=price));
            }
            var reason=input.Level>=limit ? "equipment_level_limit" : current==null ? "reinforcement_price_unknown"
                : offers.Count==0 ? "reinforcement_outcome_unknown" : null;
            return new(input.EquipmentId,input.TemplateId,input.EquipmentRevision,input.Revision,revision,
                input.Level,limit,current,offers.ToArray(),reason);
        };
    }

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
