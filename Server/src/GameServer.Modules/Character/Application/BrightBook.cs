using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Protocol;

namespace TranKyLoanThe.GameServer.Modules.Character;

public static class BrightBook
{
    // Rights and unlocks are checked by Wardrobe. Reject an entire inconsistent
    // snapshot rather than projecting a partial bonus from whichever rows survived.
    public static BookEffects? Evaluate(BrightBookPolicy rules,int sex,IReadOnlyList<BrightBookSlot> placements)
    {
        if (sex is not (1 or 2)) return null;
        var filled=new HashSet<int>();
        var used=new HashSet<int>();
        foreach (var slot in placements)
            if (!rules.Cells.TryGetValue(slot.SlotId,out var cell) || cell.BookId!=slot.BookId ||
                cell.Links.Length!=0 || rules.Qualities.GetValueOrDefault(slot.FashionId)!=cell.Quality ||
                !filled.Add(slot.SlotId) || !used.Add(slot.FashionId))
                return null;

        var values=new SortedDictionary<int,long>();
        void Add(int[][] pairs)
        {
            foreach (var pair in pairs)
                values[pair[0]]=checked(values.GetValueOrDefault(pair[0])+pair[1]);
        }
        int gifts=0;
        long attack=0,anger=0;
        var lines=new int[rules.Pages.Length];
        foreach (var cell in rules.Cells.Values)
        {
            if (cell.Links.Length==0)
            {
                if (filled.Contains(cell.Id)) Add(cell.Affixes);
            }
            else if (cell.Links.All(filled.Contains))
            {
                lines[cell.BookId-1]++;
                Add(cell.Affixes);
            }
        }
        // FashionBrightBookData.resetActivateGiftAttr processes the sex-specific
        // gift first. resetFightRatioValue checks it again AFTER ordinary talents.
        foreach (var page in rules.Pages)
        {
            int count=lines[page.Id-1];
            var skill=page.Special.ElementAtOrDefault(sex-1);
            if (skill!=null && count>=skill.Lines && gifts>=page.RequiredGifts) gifts++;
            foreach (var gift in page.Gifts)
                if (count>=gift.Lines && gifts>=page.RequiredGifts)
                {
                    gifts++;
                    Add(gift.Affixes);
                }
            if (skill!=null && count>=skill.Lines && gifts>=page.RequiredGifts)
            {
                attack=checked(attack+skill.Attack.Sum(p=>(long)p[1]));
                anger=checked(anger+skill.Anger.Sum(p=>(long)p[1]));
            }
        }
        // Skill description coefficients only. Never use these as battle damage.
        return new(rules.Revision,lines,gifts,attack/100d,anger/100d,values);
    }
}
