using System.Data.Common;

namespace ARMSGUARD.Repositories.Interfaces;

public interface IDbConnectionFactory
{
    DbConnection CreateConnection();
}
