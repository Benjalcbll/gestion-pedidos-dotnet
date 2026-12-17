using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GestionPedidos.Application.Interfaces;

public interface ICacheService
{
    Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default);
    Task SetAsync<T>(string key, T value, TimeSpan expiration, CancellationToken cancellationToken = default);
    Task<long> IncrementVersionAsync(string versionKey, CancellationToken cancellationToken = default);
    Task<long> GetVersionAsync(string versionKey, CancellationToken cancellationToken = default);
}
