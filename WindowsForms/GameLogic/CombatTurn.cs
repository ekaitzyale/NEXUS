namespace WindowsForms;

internal enum CombatAction { Attack, Defend, Reserve, UseKit }

internal sealed record TurnResult(
    IReadOnlyList<CombatAction> Player, IReadOnlyList<CombatAction> Enemy,
    int DamageDealt, int DamageTaken, int Healing, int PlayerBlocks, int EnemyBlocks, int NextPlayerPa, int NextEnemyPa);

internal sealed record CombatCheckpoint(string EnemyId, int Hp, int Kits, int Charges, int EnemyHp,
    int RemainingPa, int EnemyPa, int Number, bool UsedCharge, CombatAction[] Actions, TurnResult? Result)
{
    public bool IsValid(RoomEnemy enemy, GameSession session)
    {
        if (Hp is < 0 or > GameSession.MaxHp || Kits < 0 || Charges < 0 || Charges > session.Charges
            || (!UsedCharge && Charges != session.Charges) || EnemyHp < 0 || EnemyHp > enemy.MaxHp
            || Number <= 0 || EnemyPa < CombatTurn.BasePa || EnemyPa > (long)CombatTurn.BasePa * Number
            || Actions is null || Actions.Length > CombatTurn.MaxPa || !Actions.All(action => Enum.IsDefined(action)))
            return false;

        int available = session.Charges - Charges;
        int totalPa = RemainingPa + Actions.Length;
        if (RemainingPa < 0 || RemainingPa > CombatTurn.MaxPa || totalPa > CombatTurn.MaxPa
            || totalPa < CombatTurn.BasePa + available
            || (Number == 1 && (totalPa != CombatTurn.BasePa + available || UsedCharge != (available > 0))))
            return false;

        int usedKits = Actions.Count(action => action == CombatAction.UseKit);
        int missingHp = GameSession.MaxHp - session.Hp;
        if (usedKits > session.Kits || (usedKits > 0 && (usedKits - 1) * CombatTurn.KitHealing >= missingHp))
            return false;

        if (Result is not { } result)
            return Hp == session.Hp && Kits == session.Kits && EnemyHp > 0
                && (Number != 1 || EnemyHp == enemy.MaxHp);

        if (RemainingPa != 0 || (session.RequiresTutorialCharge && !UsedCharge && Charges == GameSession.InitialCharges)
            || result.Player is null || !result.Player.SequenceEqual(Actions)
            || result.Enemy is null || result.Enemy.Count != EnemyPa
            || !result.Enemy.All(action => Enum.IsDefined(action) && action != CombatAction.UseKit))
            return false;

        int attacks = Actions.Count(action => action == CombatAction.Attack);
        int enemyAttacks = result.Enemy.Count(action => action == CombatAction.Attack);
        int playerBlocks = Math.Min(enemyAttacks, Actions.Count(action => action == CombatAction.Defend));
        int enemyBlocks = Math.Min(attacks, result.Enemy.Count(action => action == CombatAction.Defend));
        int healing = Math.Min(missingHp, usedKits * CombatTurn.KitHealing);
        int damage = (attacks - enemyBlocks) * CombatTurn.PlayerDamage;
        int received = (int)Math.Min(session.Hp + healing, (long)(enemyAttacks - playerBlocks) * enemy.Damage);
        return result.PlayerBlocks == playerBlocks && result.EnemyBlocks == enemyBlocks
            && result.Healing == healing && Kits == session.Kits - usedKits
            && result.DamageTaken == received && Hp == session.Hp + healing - received
            && result.DamageDealt >= 0 && result.DamageDealt <= enemy.MaxHp - EnemyHp
            && (EnemyHp > 0 ? result.DamageDealt == damage : result.DamageDealt > 0 && result.DamageDealt <= damage)
            && (Number != 1 || EnemyHp + result.DamageDealt == enemy.MaxHp)
            && result.NextPlayerPa == Math.Min(CombatTurn.MaxPa, CombatTurn.BasePa + Actions.Count(action => action == CombatAction.Reserve))
            && result.NextEnemyPa == (long)CombatTurn.BasePa + result.Enemy.Count(action => action == CombatAction.Reserve);
    }
}

internal sealed class CombatTurn(int hp, int kits, int charges, int enemyMaxHp = 40, int enemyDamage = 10,
    bool tutorialChargeLimit = false)
{
    public const int BasePa = 3;
    public const int MaxPa = 10;
    public const int PlayerDamage = 20;
    public const int KitHealing = 30;

    private readonly List<CombatAction> actions = new();
    private int enemyPa = BasePa;
    private TurnResult? result;
    public IReadOnlyList<CombatAction> Actions => actions;
    public int Hp { get; private set; } = hp;
    public int Kits { get; private set; } = kits;
    public int Charges { get; private set; } = charges;
    public int EnemyHp { get; private set; } = enemyMaxHp;
    public int EnemyMaxHp { get; } = enemyMaxHp;
    public int EnemyDamage => enemyDamage;
    public int RemainingPa { get; private set; } = BasePa;
    public int Number { get; private set; } = 1;
    public bool UsedCharge { get; private set; }
    public TurnResult? Result => result;

    public CombatCheckpoint Capture(string enemyId) =>
        new(enemyId, Hp, Kits, Charges, EnemyHp, RemainingPa, enemyPa, Number, UsedCharge, actions.ToArray(), result);

    public static CombatTurn Restore(CombatCheckpoint checkpoint, RoomEnemy enemy, bool tutorialChargeLimit = false)
    {
        var turn = new CombatTurn(checkpoint.Hp, checkpoint.Kits, checkpoint.Charges, enemy.MaxHp, enemy.Damage,
            tutorialChargeLimit)
        {
            EnemyHp = checkpoint.EnemyHp,
            RemainingPa = checkpoint.RemainingPa,
            enemyPa = checkpoint.EnemyPa,
            Number = checkpoint.Number,
            UsedCharge = checkpoint.UsedCharge,
            result = checkpoint.Result
        };
        turn.actions.AddRange(checkpoint.Actions);
        return turn;
    }
    public int TotalPa => RemainingPa + actions.Count;
    public int PlannedReserves => actions.Count(action => action == CombatAction.Reserve);
    public int PlannedNextPa => Math.Min(MaxPa, BasePa + PlannedReserves);
    public int PlannedHealing => Math.Min(GameSession.MaxHp - Hp, actions.Count(action => action == CombatAction.UseKit) * KitHealing);
    public int SelectableCharges => result is not null ? 0 :
        Math.Min(tutorialChargeLimit ? (UsedCharge || Charges < GameSession.InitialCharges ? 0 : 1) : Charges,
            MaxPa - TotalPa);
    public bool NeedsTutorialCharge => tutorialChargeLimit && !UsedCharge && Charges == GameSession.InitialCharges;
    public bool CanResolve => result is null && RemainingPa == 0 && !NeedsTutorialCharge;
    public bool CanUseKit
    {
        get
        {
            int queuedKits = actions.Count(action => action == CombatAction.UseKit);
            return queuedKits < Kits && queuedKits * KitHealing < GameSession.MaxHp - Hp;
        }
    }

    public bool AllocateCharges(int count)
    {
        if (count <= 0 || count > SelectableCharges) return false;
        Charges -= count;
        RemainingPa += count;
        UsedCharge = true;
        return true;
    }

    public bool Choose(CombatAction action)
    {
        if (result is not null || RemainingPa <= 0 || (action == CombatAction.UseKit && !CanUseKit)) return false;
        actions.Add(action);
        RemainingPa--;
        return true;
    }

    public void Undo()
    {
        if (result is not null || actions.Count == 0) return;
        actions.RemoveAt(actions.Count - 1);
        RemainingPa++;
    }

    public TurnResult Resolve(Random random)
    {
        if (!CanResolve) throw new InvalidOperationException();
        int attacks = actions.Count(a => a == CombatAction.Attack);
        int defenses = actions.Count(a => a == CombatAction.Defend);
        int usedKits = actions.Count(a => a == CombatAction.UseKit);
        int healing = PlannedHealing;
        Hp += healing;
        Kits -= usedKits;

        var enemyActions = new List<CombatAction>();
        for (int i = 0; i < enemyPa; i++)
        {
            int roll = random.Next(100);
            if (EnemyHp <= PlayerDamage && attacks > 0 && roll < 65)
                enemyActions.Add(CombatAction.Defend);
            else if (defenses >= 2 && roll < 45)
                enemyActions.Add(CombatAction.Reserve);
            else if (roll < 62)
                enemyActions.Add(CombatAction.Attack);
            else if (roll < 82)
                enemyActions.Add(CombatAction.Defend);
            else
                enemyActions.Add(CombatAction.Reserve);
        }

        int enemyAttacks = enemyActions.Count(a => a == CombatAction.Attack);
        int playerBlocks = Math.Min(enemyAttacks, defenses);
        int enemyBlocks = Math.Min(attacks, enemyActions.Count(a => a == CombatAction.Defend));
        int dealt = Math.Min(EnemyHp, (attacks - enemyBlocks) * PlayerDamage);
        int received = Math.Min(Hp, (enemyAttacks - playerBlocks) * EnemyDamage);
        EnemyHp -= dealt;
        Hp -= received;

        result = new TurnResult(actions.ToArray(), enemyActions.AsReadOnly(), dealt, received, healing,
            playerBlocks, enemyBlocks, PlannedNextPa, BasePa + enemyActions.Count(a => a == CombatAction.Reserve));
        return result;
    }

    public void Next()
    {
        if (result is null || Hp == 0 || EnemyHp == 0) throw new InvalidOperationException();
        RemainingPa = result.NextPlayerPa;
        enemyPa = result.NextEnemyPa;
        Number++;
        actions.Clear();
        result = null;
    }
}
