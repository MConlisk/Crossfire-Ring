namespace CrossfireRing.Core.Ecs;

public interface ISystem
{
    void Update(float deltaTime);
}

/// <summary>Fixed, explicit order: movement, combat, objectives, then cleanup. No reflection, no hidden magic.</summary>
public sealed class SystemSchedule
{
    private readonly List<ISystem> _systems = new();

    public void Add(ISystem system) => _systems.Add(system);

    public void Update(float deltaTime)
    {
        for (int i = 0; i < _systems.Count; i++) _systems[i].Update(deltaTime);
    }
}
