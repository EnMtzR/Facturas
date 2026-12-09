using System.Threading;

namespace Facturas.Web.Hosting;

/// <summary>
/// Garantiza una sola instancia de Facturas por usuario. El mutex se mantiene tomado
/// mientras la aplicación vive, de modo que un segundo doble clic en el acceso directo
/// espere a la primera instancia en vez de migrar la base SQLite al mismo tiempo.
/// </summary>
public sealed class SingleInstanceLock : IDisposable
{
    public const string DefaultName = @"Local\Facturas-App";

    private readonly Mutex _mutex;

    private SingleInstanceLock(Mutex mutex) => _mutex = mutex;

    /// <summary>Devuelve <c>null</c> cuando otra instancia ya tiene el cerrojo.</summary>
    public static SingleInstanceLock? TryAcquire(string mutexName = DefaultName)
    {
        var mutex = new Mutex(initiallyOwned: true, mutexName, out var createdNew);
        if (createdNew)
        {
            return new SingleInstanceLock(mutex);
        }

        mutex.Dispose();
        return null;
    }

    public void Dispose()
    {
        _mutex.ReleaseMutex();
        _mutex.Dispose();
    }
}
