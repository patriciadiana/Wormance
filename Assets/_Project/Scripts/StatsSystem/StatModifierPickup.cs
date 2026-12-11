using System;
using UnityEngine;

public class StatModifierPickup : Pickup
{
    public enum OperatorType { Add, Multiply }
    public enum EffectMode { TimedModifier, ImmediateChange }

    [SerializeField, Tooltip("The affected stat. A heart pickup can target Love or Happiness.")]
    StatsType type = StatsType.Sleep;
    [SerializeField] OperatorType opTYPE = OperatorType.Add;
    [SerializeField] int value = 10;
    [SerializeField] EffectMode effectMode = EffectMode.TimedModifier;
    [SerializeField] float duration = 5f;

    protected override void ApplyPickupEffect(Stats stats)
    {
        switch (effectMode)
        {
            case EffectMode.ImmediateChange:
                stats.Modify(type, value);
                return;
            case EffectMode.TimedModifier:
                break;
            default:
                throw new ArgumentOutOfRangeException();
        }

        StatModifier modifier = opTYPE switch
        {
            OperatorType.Add => new BasicStatModifier(type, duration, v => v + value),
            OperatorType.Multiply => new BasicStatModifier(type, duration, v => v * value),
            _ => throw new ArgumentOutOfRangeException()
        };

        stats.mediator.AddModifier(modifier);
    }
}
