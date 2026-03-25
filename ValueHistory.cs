using System.Collections.Generic;

namespace RealEstateMod;

/// <summary>
/// Ring buffer for tracking property value history.
/// Used to display sparkline charts in the UI.
/// </summary>
public class ValueHistory
{
    private readonly int _maxEntries;
    private readonly List<float> _values;

    public ValueHistory(int maxEntries = 20)
    {
        _maxEntries = maxEntries;
        _values = new List<float>(maxEntries);
    }

    /// <summary>Add a new value to the history. Oldest values are dropped when full.</summary>
    public void Add(float value)
    {
        _values.Add(value);
        while (_values.Count > _maxEntries)
            _values.RemoveAt(0);
    }

    /// <summary>Get all stored values (oldest first).</summary>
    public List<float> GetAll() => new(_values);

    /// <summary>Number of stored values.</summary>
    public int Count => _values.Count;

    /// <summary>Whether the buffer has enough data for a meaningful chart.</summary>
    public bool HasData => _values.Count >= 2;

    /// <summary>Get the most recent value, or 0 if empty.</summary>
    public float Latest => _values.Count > 0 ? _values[_values.Count - 1] : 0f;

    /// <summary>Get the trend direction: positive = up, negative = down, 0 = flat.</summary>
    public float Trend
    {
        get
        {
            if (_values.Count < 2) return 0f;
            return _values[_values.Count - 1] - _values[0];
        }
    }

    /// <summary>Clear all stored values.</summary>
    public void Clear() => _values.Clear();

    /// <summary>Initialize from saved values.</summary>
    public void LoadFrom(List<float>? saved)
    {
        _values.Clear();
        if (saved == null) return;
        foreach (var v in saved)
        {
            _values.Add(v);
            if (_values.Count >= _maxEntries) break;
        }
    }

    /// <summary>Get values for serialization.</summary>
    public List<float> ToSaveData() => new(_values);
}
