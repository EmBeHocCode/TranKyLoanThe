using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;

namespace TranKyLoanThe.GameServer.Modules.Equipment;

public sealed partial class EquipmentService
{
    public RefinementQuote Refinement(string account,long equipmentId)
    {
        if (equipmentId<1) throw new GameFault(400,"invalid_equipment");
        var policy=catalog.Refinement();
        return assets.ReadRefinement(account,equipmentId,policy?.Rules.ItemExp.Keys.AsEnumerable() ?? [],
            RefineEvaluator(policy));
    }

    public RefinementResult Refine(string account,RefineEquipment request)
    {
        if (request.EquipmentId<1 || request.EquipmentRevision<1 ||
            string.IsNullOrWhiteSpace(request.ConfigRevision) || request.ConfigRevision.Length>256 ||
            request.Steps is not (0 or 1 or 10) ||
            (request.Steps==0 ? request.Materials is not { Count:>0 and <=4 } ||
                request.Materials.Any(x=>x.Value<=0) : request.Materials!=null))
            throw new GameFault(400,"invalid_refinement");
        var policy=catalog.Refinement();
        var evaluate=RefineEvaluator(policy);
        return assets.Refine(account,request,policy?.Rules.ItemExp.Keys.AsEnumerable() ?? [],input=>
        {
            var quote=evaluate(input);
            if (request.ConfigRevision!=quote.ConfigRevision) throw new GameFault(409,"catalog_changed");
            if (quote.Level>=quote.Limit) throw new GameFault(409,"refinement_limit");
            SortedDictionary<int,int> costs;
            if (request.Steps==0)
            {
                if (!quote.Manual) throw new GameFault(409,"refinement_cost_unknown");
                costs=request.Materials!;
            }
            else
            {
                if (request.Steps==1 && quote.SingleLevel>input.CharacterLevel)
                    throw new GameFault(409,"refinement_single_locked");
                if (request.Steps==10 && quote.MultiVip is >0)
                    throw new GameFault(409,"refinement_vip_unverified");
                costs=quote.Offers.SingleOrDefault(x=>x.Steps==request.Steps)?.Materials
                    ?? throw new GameFault(409,"refinement_cost_unknown");
            }
            var rules=policy!.Rules;
            decimal gain=0;
            foreach (var (tid,count) in costs)
            {
                if (!rules.ItemExp.TryGetValue(tid,out var unit)) throw new GameFault(400,"invalid_material");
                if (input.Quantities[tid]<count) throw new GameFault(409,"insufficient_materials");
                gain+=(decimal)unit*count;
            }
            var curve=rules.Curves[rules.Arms[input.TemplateId].CurveId];
            var level=input.Level;
            decimal remaining=gain+quote.CurrentExp;
            while (level<quote.Limit && level<curve.Length && remaining>=curve[level])
                remaining-=curve[level++];
            // No evidence for refunds, discarded overflow, or carrying EXP past the cap.
            if (remaining>0 && level>=quote.Limit) throw new GameFault(409,"refinement_overflow");
            if (remaining>0 && level>=curve.Length) throw new GameFault(409,"refinement_curve_unknown");
            return new(input.Revision+1,input.EquipmentId,input.EquipmentRevision+1,level,
                checked(input.TotalExp+(long)gain),costs);
        });
    }

    private Func<RefinementInputs,RefinementQuote> RefineEvaluator(RefinementPolicy? policy)
    {
        var gear=catalog.Equipment();
        var gate=unlocks.FindUnlock(22);
        return input=>
        {
            if (gate is not {NodeId:22,RequiredLevel:>0,RequiredStage:null,RequiredVip:null})
                throw new GameFault(503,"refinement_gate_unverified");
            if (input.CharacterLevel<gate.RequiredLevel) throw new GameFault(409,"refinement_locked");
            if (!gear.Types.ContainsKey(input.TemplateId)) throw new GameFault(409,"equipment_not_allowed");
            if (policy==null || !policy.Rules.Arms.TryGetValue(input.TemplateId,out var arm))
                throw new GameFault(503,"refinement_unverified");
            var rules=policy.Rules;
            var curve=rules.Curves[arm.CurveId];
            var limit=Limit(rules,arm.Quality,input.CharacterLevel);
            var offset=input.TotalExp-curve.Take(input.Level).Sum(n=>(long)n);
            int? required=input.Level<curve.Length ? curve[input.Level] : null;
            if (input.Level>curve.Length || offset<0 || offset>=(required ?? 1))
                throw new GameFault(409,"refinement_state_mismatch");
            var offers=new List<RefinementOffer>();
            foreach (var p in rules.Payments ?? [])
            {
                if (p.TemplateId!=input.TemplateId || p.Level!=input.Level || p.CurrentExp!=offset ||
                    p.Steps>limit-input.Level) continue;
                // Positive VIP needs an authoritative entitlement source, unavailable in V4.
                if (p.Steps==1 ? rules.SingleLevel>input.CharacterLevel : rules.MultiVip!=0) continue;
                offers.Add(new(p.Steps,p.Materials,p.Materials.All(x=>input.Quantities[x.Key]>=x.Value)));
            }
            var materials=rules.ItemExp.Select(x=>new RefinementMaterial(x.Key,x.Value,input.Quantities[x.Key])).ToArray();
            return new(input.EquipmentId,input.EquipmentRevision,input.Revision,
                $"{policy.Revision}/{gear.Revision}/{gate.Revision}",input.TemplateId,input.Level,limit,(int)offset,
                required,arm.ManualItemsOnly==true && required!=null && input.Level<limit,
                rules.SingleLevel,rules.MultiVip,materials,offers.ToArray());
        };
    }

    public static int Limit(RefinementRules rules,int quality,int characterLevel)
    {
        // UserData.getProgressMaxArmRed walks the original list backwards with strict >.
        if (quality>=6)
        {
            foreach (var step in (rules.RedLimits ?? []).Reverse())
                if (characterLevel>step[0]) return step[1];
            return 0;
        }
        var f=rules.Factor;
        return (int)Math.Min(Math.Floor(f[0]/10000d*characterLevel+f[1]),f[2]);
    }
}
