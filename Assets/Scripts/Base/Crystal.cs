using System;
using UnityEngine;

// Kryształ na środku mapy. Przeciwnicy chcą go zniszczyć.
// Obiekt: SpriteRenderer + Collider2D (NIE trigger) + ten skrypt.
public class Crystal : MonoBehaviour
{
    [SerializeField] private float maxHealth = 100f;
    [Tooltip("Zatrzymaj grę (Time.timeScale = 0), gdy kryształ zostanie zniszczony")]
    [SerializeField] private bool pauseOnDestroy = true;
    [SerializeField] private bool showDebugGui = true;

    public float Health { get; private set; }
    public float MaxHealth => maxHealth;
    public bool IsDestroyed { get; private set; }

    public event Action<float, float> OnHealthChanged; // (aktualne HP, max HP) – do paska życia
    public event Action OnCrystalDestroyed;            // tu podepniesz ekran końca gry
    public event Action<float> OnDamaged;              // każde trafienie (ilość obrażeń)

    private void Awake()
    {
        Health = maxHealth;
    }

    public void TakeDamage(float amount)
    {
        if (IsDestroyed) return;

        Health = Mathf.Max(0f, Health - amount);
        OnDamaged?.Invoke(amount);
        OnHealthChanged?.Invoke(Health, maxHealth);

        if (Health <= 0f)
        {
            IsDestroyed = true;
            Debug.Log("Kryształ zniszczony – koniec gry!");
            OnCrystalDestroyed?.Invoke();

            if (pauseOnDestroy)
                Time.timeScale = 0f;
        }
    }

    public void Heal(float amount)
    {
        if (IsDestroyed) return;
        Health = Mathf.Min(maxHealth, Health + amount);
        OnHealthChanged?.Invoke(Health, maxHealth);
    }

    private void OnGUI()
    {
        if (!showDebugGui) return;
        string text = IsDestroyed ? "KRYSZTAŁ ZNISZCZONY – KONIEC GRY" : $"Kryształ: {Health:0}/{maxHealth:0}";
        GUI.Label(new Rect(10, 50, 400, 20), text);
    }
}
