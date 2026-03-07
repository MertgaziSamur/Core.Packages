using Core.Persistence.Dynamic;
using Core.Persistence.Paging;
using Dapper;
using Microsoft.EntityFrameworkCore.Query;
using System.Data;
using System.Linq.Expressions;

namespace Core.Persistence.Repositories;

public abstract class DapperRepositoryBase<TEntity, TEntityId>(IDbConnectionFactory connectionFactory, string tableName)
    : IAsyncRepository<TEntity, TEntityId>, IRepository<TEntity, TEntityId>
    where TEntity : Entity<TEntityId>
{
    protected readonly IDbConnectionFactory ConnectionFactory = connectionFactory;
    protected readonly string TableName = tableName;

    public IQueryable<TEntity> Query()
    {
        throw new NotSupportedException("Dapper does not support IQueryable. Use Get or GetList methods instead.");
    }

    #region Async Methods

    public async Task<TEntity> AddAsync(TEntity entity, CancellationToken cancellationToken = default)
    {
        entity.CreatedDate = DateTime.UtcNow;

        using var connection = ConnectionFactory.CreateConnection();
        var properties = GetProperties(entity);
        var columns = string.Join(", ", properties.Where(p => p != "Id").Select(p => p));
        var values = string.Join(", ", properties.Where(p => p != "Id").Select(p => $"@{p}"));

        var sql = $"INSERT INTO {TableName} ({columns}) VALUES ({values}); SELECT CAST(SCOPE_IDENTITY() as int)";
        var command = new CommandDefinition(sql, entity, cancellationToken: cancellationToken);
        var id = await connection.ExecuteScalarAsync<int>(command);

        entity.Id = (TEntityId)(object)id;
        return entity;
    }

    public async Task<ICollection<TEntity>> AddRangeAsync(ICollection<TEntity> entities, CancellationToken cancellationToken = default)
    {
        using var connection = ConnectionFactory.CreateConnection();
        connection.Open();
        using var transaction = connection.BeginTransaction();

        try
        {
            foreach (var entity in entities)
            {
                entity.CreatedDate = DateTime.UtcNow;
                var properties = GetProperties(entity);
                var columns = string.Join(", ", properties.Where(p => p != "Id").Select(p => p));
                var values = string.Join(", ", properties.Where(p => p != "Id").Select(p => $"@{p}"));

                var sql = $"INSERT INTO {TableName} ({columns}) VALUES ({values}); SELECT CAST(SCOPE_IDENTITY() as int)";
                var command = new CommandDefinition(sql, entity, transaction, cancellationToken: cancellationToken);
                var id = await connection.ExecuteScalarAsync<int>(command);
                entity.Id = (TEntityId)(object)id;
            }

            transaction.Commit();
            return entities;
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    public async Task<TEntity> UpdateAsync(TEntity entity, CancellationToken cancellationToken = default)
    {
        entity.UpdatedDate = DateTime.UtcNow;

        using var connection = ConnectionFactory.CreateConnection();
        var properties = GetProperties(entity).Where(p => p != "Id");
        var setClause = string.Join(", ", properties.Select(p => $"{p} = @{p}"));

        var sql = $"UPDATE {TableName} SET {setClause} WHERE Id = @Id";
        var command = new CommandDefinition(sql, entity, cancellationToken: cancellationToken);
        await connection.ExecuteAsync(command);
        return entity;
    }

    public async Task<ICollection<TEntity>> UpdateRangeAsync(ICollection<TEntity> entities, CancellationToken cancellationToken = default)
    {
        using var connection = ConnectionFactory.CreateConnection();
        connection.Open();
        using var transaction = connection.BeginTransaction();

        try
        {
            foreach (var entity in entities)
            {
                entity.UpdatedDate = DateTime.UtcNow;
                var properties = GetProperties(entity).Where(p => p != "Id");
                var setClause = string.Join(", ", properties.Select(p => $"{p} = @{p}"));

                var sql = $"UPDATE {TableName} SET {setClause} WHERE Id = @Id";
                var command = new CommandDefinition(sql, entity, transaction, cancellationToken: cancellationToken);
                await connection.ExecuteAsync(command);
            }

            transaction.Commit();
            return entities;
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    public async Task<TEntity> DeleteAsync(TEntity entity, bool permanent = false, CancellationToken cancellationToken = default)
    {
        using var connection = ConnectionFactory.CreateConnection();

        if (permanent)
        {
            var sql = $"DELETE FROM {TableName} WHERE Id = @Id";
            var command = new CommandDefinition(sql, new { entity.Id }, cancellationToken: cancellationToken);
            await connection.ExecuteAsync(command);
        }
        else
        {
            await SetEntityAsSoftDeletedAsync(entity, connection, cancellationToken: cancellationToken);
        }

        return entity;
    }

    public async Task<ICollection<TEntity>> DeleteRangeAsync(ICollection<TEntity> entities, bool permanent = false, CancellationToken cancellationToken = default)
    {
        using var connection = ConnectionFactory.CreateConnection();
        connection.Open();
        using var transaction = connection.BeginTransaction();

        try
        {
            foreach (var entity in entities)
            {
                if (permanent)
                {
                    var sql = $"DELETE FROM {TableName} WHERE Id = @Id";
                    var command = new CommandDefinition(sql, new { entity.Id }, transaction, cancellationToken: cancellationToken);
                    await connection.ExecuteAsync(command);
                }
                else
                {
                    await SetEntityAsSoftDeletedAsync(entity, connection, transaction, cancellationToken);
                }
            }

            transaction.Commit();
            return entities;
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    public async Task<TEntity?> GetAsync(
        Expression<Func<TEntity, bool>> predicate,
        Func<IQueryable<TEntity>, IIncludableQueryable<TEntity, object>>? include = null,
        bool withDeleted = false,
        bool enableTracking = true,
        CancellationToken cancellationToken = default)
    {
        using var connection = ConnectionFactory.CreateConnection();

        var whereClause = BuildWhereClause(predicate, withDeleted, out var parameters);
        var sql = $"SELECT * FROM {TableName} WHERE {whereClause}";

        return await connection.QueryFirstOrDefaultAsync<TEntity>(sql, parameters);
    }

    public async Task<Paginate<TEntity>> GetListAsync(
        Expression<Func<TEntity, bool>>? predicate = null,
        Func<IQueryable<TEntity>, IOrderedQueryable<TEntity>>? orderBy = null,
        Func<IQueryable<TEntity>, IIncludableQueryable<TEntity, object>>? include = null,
        int index = 0,
        int size = 10,
        bool withDeleted = false,
        bool enableTracking = true,
        CancellationToken cancellationToken = default)
    {
        using var connection = ConnectionFactory.CreateConnection();

        var whereClause = BuildWhereClause(predicate, withDeleted, out var parameters);
        var orderByClause = BuildOrderByClause(orderBy);

        var countSql = $"SELECT COUNT(*) FROM {TableName} WHERE {whereClause}";
        var count = await connection.ExecuteScalarAsync<int>(countSql, parameters);

        var offset = index * size;
        var dataSql = $"SELECT * FROM {TableName} WHERE {whereClause} {orderByClause} OFFSET {offset} ROWS FETCH NEXT {size} ROWS ONLY";
        var items = await connection.QueryAsync<TEntity>(dataSql, parameters);

        return new Paginate<TEntity>
        {
            Items = items.ToList(),
            Index = index,
            Size = size,
            Count = count,
            Pages = (int)Math.Ceiling(count / (double)size)
        };
    }

    public async Task<IQueryable<TEntity>> GetListAsync(Expression<Func<TEntity,
        bool>>? predicate = null,
        Func<IQueryable<TEntity>, IOrderedQueryable<TEntity>>? orderBy = null,
        Func<IQueryable<TEntity>, IIncludableQueryable<TEntity, object>>? include = null,
        bool withDeleted = false,
        bool enableTracking = true,
        CancellationToken cancellationToken = default)
    {
        using var connection = ConnectionFactory.CreateConnection();

        var whereClause = BuildWhereClause(predicate, withDeleted, out var parameters);
        var orderByClause = BuildOrderByClause(orderBy);

        var sql = $"SELECT * FROM {TableName} WHERE {whereClause} {orderByClause}";

        var items = await connection.QueryAsync<TEntity>(sql, parameters);

        IQueryable<TEntity> query = items.AsQueryable();

        if (predicate != null)
            query = query.Where(predicate);

        if (orderBy != null)
            query = orderBy(query);

        return query;
    }

    public async Task<Paginate<TEntity>> GetListByDynamicAsync(
        DynamicQuery dynamic,
        Expression<Func<TEntity, bool>>? predicate = null,
        Func<IQueryable<TEntity>, IIncludableQueryable<TEntity, object>>? include = null,
        int index = 0,
        int size = 10,
        bool withDeleted = false,
        bool enableTracking = true,
        CancellationToken cancellationToken = default)
    {
        using var connection = ConnectionFactory.CreateConnection();

        var dynamicWhere = BuildDynamicWhereClause(dynamic, out var dynamicParams);
        var parameters = new DynamicParameters();

        string predicateWhere;
        if (predicate != null)
        {
            predicateWhere = BuildWhereClause(predicate, withDeleted, out var predicateParams);
            parameters.AddDynamicParams(predicateParams);
        }
        else
        {
            predicateWhere = withDeleted ? "1=1" : "DeletedDate IS NULL";
        }

        if (dynamicParams != null)
            parameters.AddDynamicParams(dynamicParams);

        var whereClause = $"({predicateWhere}) AND ({dynamicWhere})";
        var orderByClause = BuildDynamicOrderByClause(dynamic);

        var countSql = $"SELECT COUNT(*) FROM {TableName} WHERE {whereClause}";
        var count = await connection.ExecuteScalarAsync<int>(countSql, parameters);

        var offset = index * size;
        var dataSql = $"SELECT * FROM {TableName} WHERE {whereClause} {orderByClause} OFFSET {offset} ROWS FETCH NEXT {size} ROWS ONLY";
        var items = await connection.QueryAsync<TEntity>(dataSql, parameters);

        return new Paginate<TEntity>
        {
            Items = items.ToList(),
            Index = index,
            Size = size,
            Count = count,
            Pages = (int)Math.Ceiling(count / (double)size)
        };
    }

    public async Task<bool> AnyAsync(
        Expression<Func<TEntity, bool>>? predicate = null,
        bool withDeleted = false,
        bool enableTracking = true,
        CancellationToken cancellationToken = default)
    {
        using var connection = ConnectionFactory.CreateConnection();

        var whereClause = BuildWhereClause(predicate, withDeleted, out var parameters);
        var sql = $"SELECT CASE WHEN EXISTS (SELECT 1 FROM {TableName} WHERE {whereClause}) THEN 1 ELSE 0 END";

        return await connection.ExecuteScalarAsync<bool>(sql, parameters);
    }

    public IQueryable<TEntity> WhereAsync(
        Expression<Func<TEntity, bool>>? predicate = null,
        Func<IQueryable<TEntity>, IOrderedQueryable<TEntity>>? orderBy = null,
        Func<IQueryable<TEntity>, IIncludableQueryable<TEntity, object>>? include = null,
        bool withDeleted = false,
        bool enableTracking = true,
        CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException("Dapper does not support IQueryable. Use Get or GetList methods instead.");
    }

    public virtual async Task MigrateAsync(CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException(
            "Dapper does not have built-in migration support. " +
            "Please override this method in your derived repository to implement custom migration logic " +
            "or use a migration tool like DbUp, FluentMigrator, or Evolve."
        );
    }

    #endregion

    #region Sync Methods
    public TEntity? Get(
        Expression<Func<TEntity, bool>> predicate,
        Func<IQueryable<TEntity>, IIncludableQueryable<TEntity, object>>? include = null,
        bool withDeleted = false,
        bool enableTracking = true)
    {
        using var connection = ConnectionFactory.CreateConnection();

        var whereClause = BuildWhereClause(predicate, withDeleted, out var parameters);
        var sql = $"SELECT * FROM {TableName} WHERE {whereClause}";

        return connection.QueryFirstOrDefault<TEntity>(sql, parameters);
    }

    public Paginate<TEntity> GetList(
        Expression<Func<TEntity, bool>>? predicate = null,
        Func<IQueryable<TEntity>, IOrderedQueryable<TEntity>>? orderBy = null,
        Func<IQueryable<TEntity>, IIncludableQueryable<TEntity, object>>? include = null,
        int index = 0,
        int size = 10,
        bool withDeleted = false,
        bool enableTracking = true)
    {
        using var connection = ConnectionFactory.CreateConnection();

        var whereClause = BuildWhereClause(predicate, withDeleted, out var parameters);
        var orderByClause = BuildOrderByClause(orderBy);

        var countSql = $"SELECT COUNT(*) FROM {TableName} WHERE {whereClause}";
        var count = connection.ExecuteScalar<int>(countSql, parameters);

        var offset = index * size;
        var dataSql = $"SELECT * FROM {TableName} WHERE {whereClause} {orderByClause} OFFSET {offset} ROWS FETCH NEXT {size} ROWS ONLY";
        var items = connection.Query<TEntity>(dataSql, parameters);

        return new Paginate<TEntity>
        {
            Items = items.ToList(),
            Index = index,
            Size = size,
            Count = count,
            Pages = (int)Math.Ceiling(count / (double)size)
        };
    }

    public IQueryable<TEntity> GetList(Expression<Func<TEntity, bool>>? predicate = null, Func<IQueryable<TEntity>, IOrderedQueryable<TEntity>>? orderBy = null, Func<IQueryable<TEntity>, IIncludableQueryable<TEntity, object>>? include = null, bool withDeleted = false, bool enableTracking = true, CancellationToken cancellationToken = default)
    {
        using var connection = ConnectionFactory.CreateConnection();

        var whereClause = BuildWhereClause(predicate, withDeleted, out var parameters);
        var orderByClause = BuildOrderByClause(orderBy);

        var sql = $"SELECT * FROM {TableName} WHERE {whereClause} {orderByClause}";

        var items = connection.Query<TEntity>(sql, parameters);

        IQueryable<TEntity> query = items.AsQueryable();

        if (predicate != null)
            query = query.Where(predicate);

        if (orderBy != null)
            query = orderBy(query);

        return query;
    }

    public Paginate<TEntity> GetListByDynamic(
        DynamicQuery dynamic,
        Expression<Func<TEntity, bool>>? predicate = null,
        Func<IQueryable<TEntity>, IIncludableQueryable<TEntity, object>>? include = null,
        int index = 0,
        int size = 10,
        bool withDeleted = false,
        bool enableTracking = true)
    {
        using var connection = ConnectionFactory.CreateConnection();

        var dynamicWhere = BuildDynamicWhereClause(dynamic, out var dynamicParams);
        var parameters = new DynamicParameters();

        string predicateWhere;
        if (predicate != null)
        {
            predicateWhere = BuildWhereClause(predicate, withDeleted, out var predicateParams);
            parameters.AddDynamicParams(predicateParams);
        }
        else
        {
            predicateWhere = withDeleted ? "1=1" : "DeletedDate IS NULL";
        }

        if (dynamicParams != null)
            parameters.AddDynamicParams(dynamicParams);

        var whereClause = $"({predicateWhere}) AND ({dynamicWhere})";
        var orderByClause = BuildDynamicOrderByClause(dynamic);

        var countSql = $"SELECT COUNT(*) FROM {TableName} WHERE {whereClause}";
        var count = connection.ExecuteScalar<int>(countSql, parameters);

        var offset = index * size;
        var dataSql = $"SELECT * FROM {TableName} WHERE {whereClause} {orderByClause} OFFSET {offset} ROWS FETCH NEXT {size} ROWS ONLY";
        var items = connection.Query<TEntity>(dataSql, parameters);

        return new Paginate<TEntity>
        {
            Items = items.ToList(),
            Index = index,
            Size = size,
            Count = count,
            Pages = (int)Math.Ceiling(count / (double)size)
        };
    }

    public bool Any(
        Expression<Func<TEntity, bool>>? predicate = null,
        bool withDeleted = false,
        bool enableTracking = true)
    {
        using var connection = ConnectionFactory.CreateConnection();

        var whereClause = BuildWhereClause(predicate, withDeleted, out var parameters);
        var sql = $"SELECT CASE WHEN EXISTS (SELECT 1 FROM {TableName} WHERE {whereClause}) THEN 1 ELSE 0 END";

        return connection.ExecuteScalar<bool>(sql, parameters);
    }

    public IQueryable<TEntity> Where(
        Expression<Func<TEntity, bool>>? predicate = null,
        Func<IQueryable<TEntity>, IOrderedQueryable<TEntity>>? orderBy = null,
        Func<IQueryable<TEntity>, IIncludableQueryable<TEntity, object>>? include = null,
        bool withDeleted = false,
        bool enableTracking = true)
    {
        throw new NotSupportedException("Dapper does not support IQueryable. Use Get or GetList methods instead.");
    }

    public TEntity Add(TEntity entity)
    {
        entity.CreatedDate = DateTime.UtcNow;

        using var connection = ConnectionFactory.CreateConnection();
        var properties = GetProperties(entity);
        var columns = string.Join(", ", properties.Where(p => p != "Id").Select(p => p));
        var values = string.Join(", ", properties.Where(p => p != "Id").Select(p => $"@{p}"));

        var sql = $"INSERT INTO {TableName} ({columns}) VALUES ({values}); SELECT CAST(SCOPE_IDENTITY() as int)";
        var id = connection.ExecuteScalar<int>(sql, entity);

        entity.Id = (TEntityId)(object)id;
        return entity;
    }

    public ICollection<TEntity> AddRange(ICollection<TEntity> entities)
    {
        using var connection = ConnectionFactory.CreateConnection();
        connection.Open();
        using var transaction = connection.BeginTransaction();

        try
        {
            foreach (var entity in entities)
            {
                entity.CreatedDate = DateTime.UtcNow;
                var properties = GetProperties(entity);
                var columns = string.Join(", ", properties.Where(p => p != "Id").Select(p => p));
                var values = string.Join(", ", properties.Where(p => p != "Id").Select(p => $"@{p}"));

                var sql = $"INSERT INTO {TableName} ({columns}) VALUES ({values}); SELECT CAST(SCOPE_IDENTITY() as int)";
                var id = connection.ExecuteScalar<int>(sql, entity, transaction);
                entity.Id = (TEntityId)(object)id;
            }

            transaction.Commit();
            return entities;
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    public TEntity Update(TEntity entity)
    {
        entity.UpdatedDate = DateTime.UtcNow;

        using var connection = ConnectionFactory.CreateConnection();
        var properties = GetProperties(entity).Where(p => p != "Id");
        var setClause = string.Join(", ", properties.Select(p => $"{p} = @{p}"));

        var sql = $"UPDATE {TableName} SET {setClause} WHERE Id = @Id";
        connection.Execute(sql, entity);
        return entity;
    }

    public ICollection<TEntity> UpdateRange(ICollection<TEntity> entities)
    {
        using var connection = ConnectionFactory.CreateConnection();
        connection.Open();
        using var transaction = connection.BeginTransaction();

        try
        {
            foreach (var entity in entities)
            {
                entity.UpdatedDate = DateTime.UtcNow;
                var properties = GetProperties(entity).Where(p => p != "Id");
                var setClause = string.Join(", ", properties.Select(p => $"{p} = @{p}"));

                var sql = $"UPDATE {TableName} SET {setClause} WHERE Id = @Id";
                connection.Execute(sql, entity, transaction);
            }

            transaction.Commit();
            return entities;
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    public TEntity Delete(TEntity entity, bool permanent = false)
    {
        using var connection = ConnectionFactory.CreateConnection();

        if (permanent)
        {
            var sql = $"DELETE FROM {TableName} WHERE Id = @Id";
            connection.Execute(sql, new { entity.Id });
        }
        else
        {
            SetEntityAsSoftDeleted(entity, connection);
        }

        return entity;
    }

    public ICollection<TEntity> DeleteRange(ICollection<TEntity> entities, bool permanent = false)
    {
        using var connection = ConnectionFactory.CreateConnection();
        connection.Open();
        using var transaction = connection.BeginTransaction();

        try
        {
            foreach (var entity in entities)
            {
                if (permanent)
                {
                    var sql = $"DELETE FROM {TableName} WHERE Id = @Id";
                    connection.Execute(sql, new { entity.Id }, transaction);
                }
                else
                {
                    SetEntityAsSoftDeleted(entity, connection, transaction);
                }
            }

            transaction.Commit();
            return entities;
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    public virtual void Migrate()
    {
        throw new NotSupportedException(
            "Dapper does not have built-in migration support. " +
            "Please override this method in your derived repository to implement custom migration logic " +
            "or use a migration tool like DbUp, FluentMigrator, or Evolve."
        );
    }

    #endregion

    #region Helper Methods

    protected virtual IEnumerable<string> GetProperties(TEntity entity)
    {
        return typeof(TEntity).GetProperties()
            .Where(p => p.CanRead && p.CanWrite)
            .Select(p => p.Name);
    }

    protected virtual string BuildWhereClause(Expression<Func<TEntity, bool>>? predicate, bool withDeleted, out DynamicParameters parameters)
    {
        parameters = new DynamicParameters();
        var conditions = new List<string>();

        if (predicate != null)
        {
            var whereClause = ExpressionToSql(predicate.Body, parameters);
            conditions.Add(whereClause);
        }

        if (!withDeleted)
        {
            conditions.Add("DeletedDate IS NULL");
        }

        return conditions.Count > 0 ? string.Join(" AND ", conditions) : "1=1";
    }

    protected virtual string BuildOrderByClause(Func<IQueryable<TEntity>, IOrderedQueryable<TEntity>>? orderBy)
    {
        return "ORDER BY Id";
    }

    protected virtual string BuildDynamicWhereClause(DynamicQuery dynamic, out DynamicParameters? parameters)
    {
        parameters = new DynamicParameters();

        if (dynamic.Filter == null || dynamic.Filter.Filters == null || !dynamic.Filter.Filters.Any())
            return "1=1";

        var conditions = new List<string>();
        int paramIndex = 0;

        foreach (var filter in dynamic.Filter.Filters)
        {
            var condition = BuildFilterCondition(filter, parameters, ref paramIndex);
            conditions.Add(condition);
        }

        var logic = dynamic.Filter.Logic?.ToUpper() ?? "AND";
        return string.Join($" {logic} ", conditions);
    }

    protected virtual string BuildFilterCondition(Filter filter, DynamicParameters parameters, ref int paramIndex)
    {
        if (filter.Filters != null && filter.Filters.Any())
        {
            var subConditions = new List<string>();
            foreach (var subFilter in filter.Filters)
            {
                subConditions.Add(BuildFilterCondition(subFilter, parameters, ref paramIndex));
            }
            var logic = filter.Logic?.ToUpper() ?? "AND";
            return $"({string.Join($" {logic} ", subConditions)})";
        }

        var paramName = $"p{paramIndex++}";
        parameters.Add(paramName, filter.Value);

        return filter.Operator?.ToLower() switch
        {
            "eq" => $"{filter.Field} = @{paramName}",
            "ne" => $"{filter.Field} != @{paramName}",
            "lt" => $"{filter.Field} < @{paramName}",
            "lte" => $"{filter.Field} <= @{paramName}",
            "gt" => $"{filter.Field} > @{paramName}",
            "gte" => $"{filter.Field} >= @{paramName}",
            "startswith" => $"{filter.Field} LIKE @{paramName} + '%'",
            "endswith" => $"{filter.Field} LIKE '%' + @{paramName}",
            "contains" => $"{filter.Field} LIKE '%' + @{paramName} + '%'",
            _ => $"{filter.Field} = @{paramName}"
        };
    }

    protected virtual string BuildDynamicOrderByClause(DynamicQuery dynamic)
    {
        if (dynamic.Sort == null || !dynamic.Sort.Any())
            return "ORDER BY Id";

        var orderByClauses = dynamic.Sort.Select(sort =>
            $"{sort.Field} {(sort.Dir?.ToUpper() == "DESC" ? "DESC" : "ASC")}"
        );

        return "ORDER BY " + string.Join(", ", orderByClauses);
    }

    protected virtual string ExpressionToSql(Expression expression, DynamicParameters parameters)
    {
        switch (expression)
        {
            case BinaryExpression binary:
                var left = ExpressionToSql(binary.Left, parameters);
                var right = ExpressionToSql(binary.Right, parameters);
                var op = binary.NodeType switch
                {
                    ExpressionType.Equal => "=",
                    ExpressionType.NotEqual => "!=",
                    ExpressionType.GreaterThan => ">",
                    ExpressionType.GreaterThanOrEqual => ">=",
                    ExpressionType.LessThan => "<",
                    ExpressionType.LessThanOrEqual => "<=",
                    ExpressionType.AndAlso => "AND",
                    ExpressionType.OrElse => "OR",
                    _ => throw new NotSupportedException($"Binary operator {binary.NodeType} is not supported")
                };
                return $"({left} {op} {right})";

            case MemberExpression member:
                return member.Member.Name;

            case ConstantExpression constant:
                var paramName = $"p{parameters.ParameterNames.Count()}";
                parameters.Add(paramName, constant.Value);
                return $"@{paramName}";

            case UnaryExpression unary when unary.NodeType == ExpressionType.Not:
                return $"NOT ({ExpressionToSql(unary.Operand, parameters)})";

            case MethodCallExpression method:
                return HandleMethodCall(method, parameters);

            default:
                throw new NotSupportedException($"Expression type {expression.GetType().Name} is not supported");
        }
    }

    protected virtual string HandleMethodCall(MethodCallExpression method, DynamicParameters parameters)
    {
        if (method.Method.DeclaringType == typeof(string))
        {
            var obj = ExpressionToSql(method.Object!, parameters);
            var arg = method.Arguments.Count > 0 ? ExpressionToSql(method.Arguments[0], parameters) : null;

            return method.Method.Name switch
            {
                "Contains" => $"{obj} LIKE '%' + {arg} + '%'",
                "StartsWith" => $"{obj} LIKE {arg} + '%'",
                "EndsWith" => $"{obj} LIKE '%' + {arg}",
                _ => throw new NotSupportedException($"String method {method.Method.Name} is not supported")
            };
        }

        throw new NotSupportedException($"Method {method.Method.Name} is not supported");
    }

    protected virtual async Task SetEntityAsSoftDeletedAsync(TEntity entity, IDbConnection connection, IDbTransaction? transaction = null, CancellationToken cancellationToken = default)
    {
        if (entity.DeletedDate.HasValue)
            return;

        entity.DeletedDate = DateTime.UtcNow;

        var sql = $"UPDATE {TableName} SET DeletedDate = @DeletedDate WHERE Id = @Id";
        var command = new CommandDefinition(sql, new { entity.DeletedDate, entity.Id }, transaction, cancellationToken: cancellationToken);
        await connection.ExecuteAsync(command);

        await CascadeSoftDeleteAsync(entity, connection, transaction);
    }

    protected virtual void SetEntityAsSoftDeleted(TEntity entity, IDbConnection connection, IDbTransaction? transaction = null)
    {
        if (entity.DeletedDate.HasValue)
            return;

        entity.DeletedDate = DateTime.UtcNow;

        var sql = $"UPDATE {TableName} SET DeletedDate = @DeletedDate WHERE Id = @Id";
        connection.Execute(sql, new { entity.DeletedDate, entity.Id }, transaction);

        CascadeSoftDelete(entity, connection, transaction);
    }

    protected virtual async Task CascadeSoftDeleteAsync(TEntity entity, IDbConnection connection, IDbTransaction? transaction = null)
    {
        await Task.CompletedTask;
    }

    protected virtual void CascadeSoftDelete(TEntity entity, IDbConnection connection, IDbTransaction? transaction = null)
    {
    }

    #endregion
}
