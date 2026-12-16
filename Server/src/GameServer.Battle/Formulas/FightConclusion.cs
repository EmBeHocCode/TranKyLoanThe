using System;

namespace TranKyLoanThe.GameServer.Battle
{
    // Counts come from the active role array, not from HP totals or the
    // report's team arrays (which also include corpses). Zero is not terminal.
    public static class FightConclusion
    {
        public const int Fighting = 0, NextWave = 1, Loss = 10, Win = 50;

        public static int Evaluate(int heroes, int enemies, int alliedCounsellors,
            int round, int limit, bool newRound, bool hasNextWave, int condition,
            int parameter, bool pvp, int attackTurn)
        {
            if (heroes < 0 || enemies < 0 || alliedCounsellors < 0 ||
                round < 1 || limit < 1 || round > limit || condition < 0 || condition > 4 ||
                (condition != 0 && parameter <= 0) || (condition == 0 && parameter != 0) ||
                ((condition == 1 || condition == 2) && parameter != limit))
                throw new ArgumentOutOfRangeException(nameof(condition), "Invalid wave or end condition.");

            // FightOperateLogic.isBattleOver ignores military counsellors.
            bool lastRound = round == limit;
            if (heroes > 0 && enemies > 0 && !(newRound && lastRound)) return Fighting;
            // isFightOver instead tests the full friendly role array.
            long friendly = (long)heroes + alliedCounsellors;
            if (friendly > 0 && hasNextWave && !lastRound && !(condition == 3 && friendly < parameter))
                return NextWave;

            bool win = heroes > 0 && (enemies == 0 || (lastRound && pvp && attackTurn != 2));
            if (condition == 1 && lastRound && enemies > 0) win = false;
            if (condition == 2 && lastRound && heroes > 0) win = true;
            if (condition == 3) win = heroes >= parameter;
            // 4199 adds hp_base to the numerator and leaves allHP at zero.
            // For live roles with positive base HP this is +Inf, else NaN.
            // Preserve for parity only. Campaign never settles this condition.
            if (condition == 4) win = heroes > 0;
            return win ? Win : Loss;
        }
    }
}
