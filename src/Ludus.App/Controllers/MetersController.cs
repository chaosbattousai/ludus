using Ludus.Domain;

namespace Ludus.App.Controllers;

/// <summary>Which meters the bar shows, and in which order.</summary>
public class MetersController(IMeterRepository meters)
{
    public event Action? Changed;

    public IReadOnlyList<Meter> List() => meters.List().OrderBy(m => m.Position).ToList();

    public void SetEnabled(long id, bool isEnabled)
    {
        meters.Update(List().Single(m => m.Id == id) with { IsEnabled = isEnabled });
        Changed?.Invoke();
    }

    /// <param name="step">-1 towards the start, 1 towards the end.</param>
    public void Move(long id, int step)
    {
        var order = List().ToList();
        var from = order.FindIndex(m => m.Id == id);
        var to = from + step;
        if (to < 0 || to >= order.Count) return;

        (order[from], order[to]) = (order[to], order[from]);
        for (var i = 0; i < order.Count; i++)
        {
            if (order[i].Position != i + 1) meters.Update(order[i] with { Position = i + 1 });
        }

        Changed?.Invoke();
    }
}
