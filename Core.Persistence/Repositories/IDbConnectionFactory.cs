using System.Data;

namespace Core.Persistence.Repositories;

public interface IDbConnectionFactory
{
    IDbConnection CreateConnection();
}

