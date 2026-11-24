/// <summary>
/// Interface untuk semua entitas yang dapat menerima kerusakan (Player, Goblin, Enemy).
/// Digunakan oleh GoblinAI, PoisonGasZone, dan sistem pertarungan biome.
/// </summary>
public interface IDamageable
{
    void TakeDamage(float amount);
}
