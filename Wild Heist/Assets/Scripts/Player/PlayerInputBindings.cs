using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Guarda os atalhos personalizados do jogador (PlayerPrefs) e aplica em todas
/// as instancias de PlayerInputActions criadas pelos scripts do player.
/// </summary>
public static class PlayerInputBindings
{
    private const string PrefsKey = "WildHeist.InputBindings";

    private static readonly List<WeakReference<PlayerInputActions>> registered = new List<WeakReference<PlayerInputActions>>();
    private static PlayerInputActions editable;

    // Instancia usada so pela tela de controles para fazer o rebind
    public static PlayerInputActions Editable
    {
        get
        {
            if (editable == null || editable.asset == null)
            {
                editable = new PlayerInputActions();
                LoadInto(editable);
            }

            return editable;
        }
    }

    public static void Register(PlayerInputActions actions)
    {
        if (actions == null)
            return;

        LoadInto(actions);
        RemoveDeadReferences();
        registered.Add(new WeakReference<PlayerInputActions>(actions));
    }

    public static void Save()
    {
        PlayerPrefs.SetString(PrefsKey, Editable.asset.SaveBindingOverridesAsJson());
        PlayerPrefs.Save();

        RemoveDeadReferences();
        foreach (WeakReference<PlayerInputActions> reference in registered)
        {
            if (reference.TryGetTarget(out PlayerInputActions actions))
                LoadInto(actions);
        }
    }

    public static void ResetAll()
    {
        Editable.asset.RemoveAllBindingOverrides();
        Save();
    }

    private static void LoadInto(PlayerInputActions actions)
    {
        if (actions == null || actions.asset == null)
            return;

        string json = PlayerPrefs.GetString(PrefsKey, string.Empty);
        if (string.IsNullOrEmpty(json))
            actions.asset.RemoveAllBindingOverrides();
        else
            actions.asset.LoadBindingOverridesFromJson(json);
    }

    private static void RemoveDeadReferences()
    {
        registered.RemoveAll(reference => !reference.TryGetTarget(out PlayerInputActions actions) || actions.asset == null);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        registered.Clear();
        editable = null;
    }
}
