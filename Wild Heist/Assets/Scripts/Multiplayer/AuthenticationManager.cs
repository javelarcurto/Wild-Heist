using UnityEngine;
using Unity.Services.Core;
using Unity.Services.Authentication;
using System.Threading.Tasks;

public class AuthenticationManager : MonoBehaviour
{
    public static AuthenticationManager Instance { get; private set; }

    private Task<bool> authTask;
    private readonly object lockObj = new object();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private async void Start()
    {
        await EnsureAuthenticatedAsync();
    }

    public Task<bool> EnsureAuthenticatedAsync()
    {
        lock (lockObj)
        {
            if (authTask != null && !authTask.IsFaulted)
                return authTask;

            authTask = PerformAuthenticationSequenceAsync();
            return authTask;
        }
    }

    private async Task<bool> PerformAuthenticationSequenceAsync()
    {
        try
        {
            if (UnityServices.State == ServicesInitializationState.Uninitialized)
                await UnityServices.InitializeAsync();

            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();

            Debug.Log("=================================");
            Debug.Log("AUTENTICAÇÃO REALIZADA COM SUCESSO!");
            Debug.Log("Player ID: " + AuthenticationService.Instance.PlayerId);
            Debug.Log("=================================");

            return true;
        }
        catch (System.Exception e)
        {
            Debug.LogError("Erro na autenticação: " + e.Message);
            lock (lockObj)
            {
                authTask = null;
            }
            return false;
        }
    }
}