using System.Text;
using System.Text.RegularExpressions;
using TranKyLoanThe.GameServer.Core;

namespace TranKyLoanThe.GameServer.Modules.Character;

public static class CharacterName
{
    public static string Validate(string? displayName)
    {
        string name = (displayName ?? "").Trim().Normalize(NormalizationForm.FormC);
        if (name.EnumerateRunes().Count() > 6)
            throw new GameFault(400, "input_length_over");
        if (!Regex.IsMatch(name, @"\A[\p{L}\p{M}\p{N}_-]+\z", RegexOptions.CultureInvariant))
            throw new GameFault(400, "invalid_char");
        return name;
    }

}
