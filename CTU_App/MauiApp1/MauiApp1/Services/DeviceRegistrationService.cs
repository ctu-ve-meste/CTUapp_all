namespace CtuApp.Services;
public class DeviceRegistrationService
{
    private readonly BookApiService _bookApiService;
    private readonly FirebaseService _firebaseService;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private bool _registeredInSession = false;

    public DeviceRegistrationService(BookApiService bookApiService, FirebaseService firebaseService)
    {
        _bookApiService = bookApiService;
        _firebaseService = firebaseService;
    }

    public bool IsRegisteredInSession => _registeredInSession;
    public async Task<bool> EnsureRegisteredAsync()
    {
        if (_registeredInSession) return true;

        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
            return false;

        await _gate.WaitAsync();
        try
        {
            if (_registeredInSession) return true;

            await _bookApiService.EnsureAuthenticatedAsync();

            bool fcmOk = await _firebaseService.RegisterDeviceAsync();
            _registeredInSession = fcmOk;
            return fcmOk;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[DeviceRegistration Chyba]: {ex.Message}");
            return false;
        }
        finally
        {
            _gate.Release();
        }
    }
}