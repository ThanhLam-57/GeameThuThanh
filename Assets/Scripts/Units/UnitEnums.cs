namespace GameThuThanh.Units
{
    /// <summary>Phe của unit (theo bộ sprite Alive / Undead).</summary>
    public enum UnitFaction
    {
        Alive = 0,
        Undead = 1,
    }

    /// <summary>Trạng thái hoạt ảnh của unit.</summary>
    public enum UnitAnimState
    {
        Idle = 0,
        Walk = 1,
        Attack = 2, // Với Wizard đây là hoạt ảnh Heal
    }
}
