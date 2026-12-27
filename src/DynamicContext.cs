using EAVFramework.DataSources;
using EAVFramework.Endpoints;
using EAVFramework.Endpoints.Query;
using EAVFramework.Endpoints.Query.OData;
using EAVFramework.Extensions;
using EAVFW.Extensions.Manifest.SDK;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.OData.Abstracts;
using Microsoft.AspNetCore.OData.Extensions;
using Microsoft.AspNetCore.OData.Query;
using Microsoft.AspNetCore.OData.Results;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.OData.UriParser;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace EAVFramework
{

    public class ODataFakeHttpRequest : HttpRequest
    {
        public override HttpContext HttpContext { get; } = new DefaultHttpContext();

        public override string Method { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }
        public override string Scheme { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }
        public override bool IsHttps { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }
        public override HostString Host { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }
        public override PathString PathBase { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }
        public override PathString Path { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }
        public override QueryString QueryString { get; set; }
        public override IQueryCollection Query { get; set; }
        public override string Protocol { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }

        public override IHeaderDictionary Headers { get; } = new HeaderDictionary();

        public override IRequestCookieCollection Cookies { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }
        public override long? ContentLength { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }
        public override string ContentType { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }
        public override Stream Body { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }

        public override bool HasFormContentType => throw new NotImplementedException();

        public override IFormCollection Form { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }

        public override Task<IFormCollection> ReadFormAsync(CancellationToken cancellationToken = default)
        {
            throw new NotImplementedException();
        }
    }
    public static class DynamicContextExtensions
    {
        //private static OdatatConverterFactory _factory = new OdatatConverterFactory();



        public static Task<PageResult<object>> ExecuteHttpRequest<TContext>(this EAVDBContext<TContext> context, string entityCollectionSchemaName, string sql, HttpRequest request, params object[] sqlparams) where TContext : DynamicContext
        {
            List<IQueryExtender<TContext>> queryInspectors = GetQueryInspectors<TContext>(request.HttpContext.RequestServices);

            context.Context.EnsureModelCreated();

            var type = context.Context.Manager.ModelDefinition.EntityDTOs[entityCollectionSchemaName.Replace(" ", "")];

            var metadataQuerySet = context.FromSqlRaw<DynamicEntity>(type, sql, sqlparams) as IQueryable;

            return Execute<TContext>(request, type, context.Context, metadataQuerySet);


        }

        private static List<IQueryExtender<TContext>> GetQueryInspectors<TContext>(IServiceProvider serviceProvider) where TContext : DynamicContext
        {
            var t1 = typeof(IQueryExtender<>).MakeGenericType(typeof(TContext));
            var t2 = typeof(IEnumerable<>).MakeGenericType(t1);
            var queryInspectors = (serviceProvider.GetService(t2) as IEnumerable).Cast<IQueryExtender<TContext>>()
                .ToList();
            return queryInspectors;
        }

        public static Task<PageResult<object>> ExecuteHttpRequest<TContext>(this TContext context, string entityCollectionSchemaName, HttpRequest request) where TContext : DynamicContext
        {


            context.EnsureModelCreated();

            var type = context.Manager.ModelDefinition.EntityDTOs[entityCollectionSchemaName.Replace(" ", "")];

            var metadataQuerySet = context.Set(type);

            return Execute<TContext>(request, type, context, metadataQuerySet);

        }
        public static async Task<PageResult<object>> Execute<TContext>(HttpRequest request, Type type, TContext context, IQueryable metadataQuerySet) where TContext : DynamicContext
        {
            List<IQueryExtender<TContext>> queryInspectors = GetQueryInspectors<TContext>(request.HttpContext.RequestServices);

            var queryContext = new QueryContext<TContext>
            {
                Type = type,
                Request = request,
                SkipQueryExtenders = queryInspectors.ToDictionary(x => x, v => false),
                Context = context
            };


            foreach (var queryInspector in queryInspectors.Where(q => !queryContext.SkipQueryExtenders[q]))
                metadataQuerySet = queryInspector.ApplyTo(metadataQuerySet, queryContext).Cast(type) ?? metadataQuerySet;




            if (request != null)
            {
                if (!request.Query.ContainsKey("$select") && !request.Query.ContainsKey("$apply"))
                {
                    request.QueryString = request.QueryString.Add("$select", string.Join(",", type.GetProperties().Where(p => p.GetCustomAttribute<DataMemberAttribute>() != null && p.GetCustomAttribute<InversePropertyAttribute>() == null).Select(p => p.GetCustomAttribute<DataMemberAttribute>().Name)));
                }
                var odataContext = new ODataQueryContext(context.Manager.Model, type, new Microsoft.OData.UriParser.ODataPath());
                IODataFeature odataFeature = request.HttpContext.ODataFeature();
                odataFeature.RoutePrefix = "/api/";

                odataContext.DefaultQueryConfigurations.EnableFilter = true;
                odataContext.DefaultQueryConfigurations.EnableExpand = true;
                odataContext.DefaultQueryConfigurations.EnableSelect = true;
                odataContext.DefaultQueryConfigurations.EnableCount = true;
                odataContext.DefaultQueryConfigurations.EnableSkipToken = true;

                var odata = new ODataQueryOptions(odataContext, request);

                metadataQuerySet = odata.ApplyTo(metadataQuerySet);

            }


            var items = await ((IQueryable<object>) metadataQuerySet).ToListAsync();


            //TODO - dotnet 5 and the use of system.text.json might be able to use internal clases of converts for all those types here.
            //annoying that we have to serialize them ourself.
            var resultList = new List<object>();
            var _factory = request.HttpContext.RequestServices.GetRequiredService<IODataConverterFactory>();
            foreach (var item in items)
            {
                if (item is DynamicEntity)
                {
                    resultList.Add(item);
                }
                else
                {
                    var converter = _factory.CreateConverter(item.GetType());
                    var result = converter.Convert(item, queryContext);
                    
                    resultList.Add(result.Value);
                }


            }
            var odatafeature = request.ODataFeature();

            

            return new PageResult<object>(resultList, null, odatafeature.TotalCount);


            // return metadataQuerySet;
            // var setMethod=typeof(DbContext).GetMethod("Set", new Type[] { });
            //  return setMethod.MakeGenericMethod(type.dto).Invoke(this,new object[] { }) as IQueryable;
            //  return Set<Type2>();
        }

        public static async Task<PageResult<object>> ExecuteOData<TContext>(IServiceProvider serviceProvider, IODataFeature odataFeature, string query, Type type, TContext context, IQueryable metadataQuerySet) where TContext : DynamicContext
        {
            List<IQueryExtender<TContext>> queryInspectors = GetQueryInspectors<TContext>(serviceProvider);
            var queryCol = QueryHelpers.ParseNullableQuery(query);

            var request = new ODataFakeHttpRequest()
            {
                Query = new QueryCollection(queryCol),
                QueryString = new QueryString("?" + query.TrimStart('?')),
                HttpContext =
                {
                     RequestServices = serviceProvider
                }
            };
            request.HttpContext.Features.Set<IODataFeature>(odataFeature);

            var queryContext = new QueryContext<TContext>
            {
                Type = type,
                Request = request,
                SkipQueryExtenders = queryInspectors.ToDictionary(x => x, v => false),
                Context = context
            };



            foreach (var queryInspector in queryInspectors.Where(q => !queryContext.SkipQueryExtenders[q]))
                metadataQuerySet = queryInspector.ApplyTo(metadataQuerySet, queryContext).Cast(type) ?? metadataQuerySet;



            if (!queryCol.ContainsKey("$select") && !queryCol.ContainsKey("$apply"))
            {

                request.QueryString = request.QueryString.Add("$select", string.Join(",", type.GetProperties().Where(p => p.GetCustomAttribute<DataMemberAttribute>() != null && p.GetCustomAttribute<InversePropertyAttribute>() == null).Select(p => p.GetCustomAttribute<DataMemberAttribute>().Name)));
                request.Query=new QueryCollection(QueryHelpers.ParseNullableQuery(request.QueryString.Value));
            }
            var odataContext = new ODataQueryContext(context.Manager.Model, type, new Microsoft.OData.UriParser.ODataPath());
            //  IODataFeature odataFeature = request.HttpContext.ODataFeature();
            odataFeature.RoutePrefix = "/api/";

            odataContext.DefaultQueryConfigurations.EnableFilter = true;
            odataContext.DefaultQueryConfigurations.EnableExpand = true;
            odataContext.DefaultQueryConfigurations.EnableSelect = true;
            odataContext.DefaultQueryConfigurations.EnableCount = true;
            odataContext.DefaultQueryConfigurations.EnableSkipToken = true;

            var odata = new ODataQueryOptions(odataContext, request);

            metadataQuerySet = odata.ApplyTo(metadataQuerySet);




            var items = await ((IQueryable<object>) metadataQuerySet).ToListAsync();


            //TODO - dotnet 5 and the use of system.text.json might be able to use internal clases of converts for all those types here.
            //annoying that we have to serialize them ourself.
            var resultList = new List<object>();
            var _factory = request.HttpContext.RequestServices.GetRequiredService<IODataConverterFactory>();
            foreach (var item in items)
            {
                if (item is DynamicEntity)
                {
                    resultList.Add(item);
                }
                else
                {
                    var converter = _factory.CreateConverter(item.GetType());
                    var result = converter.Convert(item, queryContext);
                    resultList.Add(result.Value);
                }


            }


            return new PageResult<object>(resultList, null, odataFeature.TotalCount);


            // return metadataQuerySet;
            // var setMethod=typeof(DbContext).GetMethod("Set", new Type[] { });
            //  return setMethod.MakeGenericMethod(type.dto).Invoke(this,new object[] { }) as IQueryable;
            //  return Set<Type2>();
        }
    }
    public interface IHasModelCacheKey
    {
        public string ModelCacheKey { get; }
    }
    public class DynamicContextModelCacheKeyFactory : IModelCacheKeyFactory
    {
        public object Create(DbContext context, bool designTime)
           => context is IHasModelCacheKey dynamicContext
               ? (context.GetType(), dynamicContext.ModelCacheKey, designTime)
               : (object) context.GetType();

        public object Create(DbContext context)
            => Create(context, false);
    }
    public class DynamicModelContextKey
    {
        public string ModelCacheKey { get; set; } = Guid.NewGuid().ToString();
    }
       
    public class DynamicModelContext : DynamicContext, IHasModelCacheKey
    {
        private readonly DynamicModelContextKey _dynamicModelContextKey;

        public DynamicModelContext(DbContextOptions<DynamicModelContext> options, DynamicModelContextKey dynamicModelContextKey, IOptions<DynamicContextOptions> modelOptions, IMigrationManager migrationManager, ILogger<DynamicModelContext> logger)
        : base(options, modelOptions, migrationManager, logger)
        {
            _dynamicModelContextKey = dynamicModelContextKey;
        }

        public string ModelCacheKey => _dynamicModelContextKey.ModelCacheKey;

        public override void ResetMigrationsContext()
        {
            _dynamicModelContextKey.ModelCacheKey = Guid.NewGuid().ToString("N");
            base.ResetMigrationsContext();
        }
    }

    public class DynamicContext : DbContext, IDynamicContext//, IHasModelCacheKey
    {
        protected readonly IOptions<DynamicContextOptions> modelOptions;
        private readonly IMigrationManager manager;
        private readonly ILogger logger;

        private const string MigrationDefaultName = "Initial";

      //  public virtual string ModelCacheKey { get; set; } = Guid.NewGuid().ToString("N");

        public IMigrationManager Manager => manager;

        protected DynamicContext(DbContextOptions options, IOptions<DynamicContextOptions> modelOptions, IMigrationManager migrationManager, ILogger logger)
          : base(options)


        {
            this.modelOptions = modelOptions;
            this.manager = migrationManager;
            this.logger = logger;

        }




        public DynamicContext(DbContextOptions<DynamicContext> options, IOptions<DynamicContextOptions> modelOptions, IMigrationManager migrationManager, ILogger<DynamicContext> logger)
        : this(options as DbContextOptions, modelOptions, migrationManager, logger as ILogger)


        {
            ChangeTracker.LazyLoadingEnabled = false;


        }
        public MigrationsInfo GetMigrations()
        {
            var types = new Dictionary<string, TypeInfo>
            {

            };
            var factories = new Dictionary<TypeInfo, Func<Migration>>();


            var latestManifest = modelOptions.Value.Manifests.First();

            manager.EnusureBuilded(LatestModelKey,  latestManifest, this.modelOptions.Value);

            if (modelOptions.Value.EnableDynamicMigrations)
            {

                var test = new ManifestDefinitionCollection();
                foreach (var manifest in modelOptions.Value.Manifests.Reverse())
                {
                    test.Add(System.Text.Json.JsonSerializer.Deserialize<ManifestDefinition>(manifest.ToString()));
                }


                int i = 0;
                foreach (var migration in test.Migrations)
                {

                    var name = $"{modelOptions.Value.Schema}_{migration.Target.Version?.Replace(".", "_") ?? MigrationDefaultName}";

                    var model = manager.CreateMigration(name, migration, this.modelOptions.Value);

                    types.Add($"{++i:D16}{name}", model.Type);
                    factories.Add(model.Type, model.MigrationFactory);
                }




                //int i = 0;
                //foreach (var migration in modelOptions.Value.Manifests
                //    .Select((m, i) => (target: m, source: i + 1 == modelOptions.Value.Manifests.Length ? new JObject() : modelOptions.Value.Manifests[i + 1]))

                //    .Reverse())
                //{

                //    var name = $"{modelOptions.Value.Schema}_{migration.target.SelectToken("$.version")?.ToString().Replace(".", "_") ?? MigrationDefaultName}";

                //    var model = manager.CreateMigration(name, migration.target, migration.source, this.modelOptions.Value);

                //    types.Add($"{++i:D16}{name}", model.Type);
                //    factories.Add(model.Type, model.MigrationFactory);
                //}
            }
            return new MigrationsInfo { Factories = factories, Types = types };


        }



        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {


            if (this.modelOptions.Value.EnableDynamicMigrations)
            {
                ConfigureMigrationAsesmbly(optionsBuilder);


            }
            base.OnConfiguring(optionsBuilder);
        }
        protected virtual void ConfigureMigrationAsesmbly(DbContextOptionsBuilder optionsBuilder)
        {
            if (!optionsBuilder.IsConfigured)
            {
                EnsureModelCreated();
            }

            // optionsBuilder.ReplaceService<IMigrationsAssembly, DbSchemaAwareMigrationAssembly>();
        }


        public ModelDefinition EnsureModelCreated()
        {

            var manifest = modelOptions.Value.Manifests.First();
            return manager.EnusureBuilded(LatestModelKey,  manifest, this.modelOptions.Value);
        }



        public string LatestModelKey => this is IHasModelCacheKey modelkey ? modelkey.ModelCacheKey : $"{modelOptions.Value.Schema}_latest";

        public virtual void ResetMigrationsContext()
        {
            //ModelCacheKey = Guid.NewGuid().ToString("N");

            if (Manager is MigrationManager man)
            {
                man.Reset(this.modelOptions.Value);
            }
         
        }


        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {

            var sw = Stopwatch.StartNew();

            //  EnsureModelCreated();
            if (this.modelOptions.Value.CreateLatestMigration)
            {
                var latestManifest = modelOptions.Value.Manifests.First();
                //   var version = latestManifest.SelectToken("$.version")?.ToString().Replace(".", "_") ?? MigrationDefaultName;

                manager.EnusureBuilded(LatestModelKey,modelOptions.Value.Manifests.First(), this.modelOptions.Value);
            }

            foreach (var en in manager.ModelDefinition.EntityDTOs)
            {
                try
                {
                    var a = modelBuilder.Entity(en.Value);
                    var config = Activator.CreateInstance(manager.ModelDefinition.EntityDTOConfigurations[en.Key]) as IEntityTypeConfiguration;
                    config.Configure(a);
                    foreach (var prop in a.Metadata.GetProperties().Where(c => (Nullable.GetUnderlyingType(c.ClrType) ?? c.ClrType) == typeof(DateTime)))
                    {
                        prop.SetValueConverter(UtcValueConverter.Instance);
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Failed to configure: {en.Key}: {en.Value.FullName}");
                    logger.LogWarning(ex, "Failed to configure: {Model}: {Class}", en.Key, en.Value.FullName);
                    throw;
                }

            }


            logger.LogTrace("Model Builded in {time}", sw.Elapsed);

            //  modelBuilder.ApplyConfiguration(new DynamicConfig());

            //  modelBuilder.ApplyConfigurationsFromAssembly(manager.Assembly);

            //var manifest = modelOptions.Value.Manifests.FirstOrDefault();
            //if(manifest != null)
            //{
            //    foreach(var entityDefinition in manifest.SelectToken("$.entities").OfType<JProperty>())
            //    {
            //        var EntitySchameName = entityDefinition.Name.Replace(" ", "");
            //        var EntityCollectionSchemaName = (entityDefinition.Value.SelectToken("$.pluralName")?.ToString() ?? EntitySchameName).Replace(" ", "");

            //        TypeBuilder entityType =
            //            myModule.DefineType(entitySchameName, TypeAttributes.Public);



            //        var dfc = entityType.DefineDefaultConstructor(MethodAttributes.Public);


            //        var entity = _entities.GetOrAdd(entityDefinition.Name, (n) => new DynamicEntity(entityDefinition));
            //        entity.ApplyConfiguration(modelBuilder);
            //    }


            //} 
            //  modelBuilder.GetType().GetMethod(nameof(ModelBuilder.ApplyConfiguration)).MakeGenericMethod(manager.EntityDTOs["Donor"].dto)
            //      .Invoke(modelBuilder,new object[] { Activator.CreateInstance(manager.EntityDTOs["Donor"].config)});
            //modelBuilder.ApplyConfiguration

            //modelBuilder.ApplyConfiguration(new DynamicEntity<Type2>());

            //foreach (var metadataEntity in _metaDataEntityList)
            //{
            //    modelBuilder.Entity(metadataEntity.EntityType).ToTable(metadataEntity.TableName, metadataEntity.SchemaName).HasKey("Id");

            //    foreach (var metaDataEntityProp in metadataEntity.Properties)
            //    {
            //        if (!metaDataEntityProp.IsNavigation)
            //        {
            //            var propBuilder = modelBuilder.Entity(metadataEntity.EntityType).Property(metaDataEntityProp.Name);

            //            if (!string.IsNullOrEmpty(metaDataEntityProp.ColumnName))
            //                propBuilder.HasColumnName(metaDataEntityProp.ColumnName);
            //        }
            //    }
            //}

            base.OnModelCreating(modelBuilder);

            this.GetDataSource().Runtime.AdaptModel(modelBuilder, manager.ModelDefinition.Entities);
        }

        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            this.GetDataSource().Runtime.BeforeSave(this);
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }

        public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
        {
            this.GetDataSource().Runtime.BeforeSave(this);
            return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        //public DbSet<DynamicEntity> Set(string entityCollectionSchemaName)
        //{
        //    var type = manager.EntityDTOs[entityCollectionSchemaName.Replace(" ", "")];//typeof(DonorDTO);//

        //    var metadataQuerySet = (DbSet<DynamicEntity>)this.GetType().GetMethod("Set", new Type[0]).MakeGenericMethod(type).Invoke(this, null);
        //    return metadataQuerySet;
        //}

        public IQueryable Set(Type type)
        {
            return (IQueryable) this.GetType().GetMethod("Set", new Type[0]).MakeGenericMethod(type).Invoke(this, null);
        }




        public string GetCollectionName(string entityLogicalName)
        {
            return manager.ModelDefinition.Entities.FirstOrDefault(x => x.Value.LogicalName == entityLogicalName).Value.CollectionSchemaName;
        }



        public EntityEntry Add(string entityName, JToken data)
        {
            var type = manager.ModelDefinition.EntityDTOs[entityName];


            //Handling Polylookups (Split mode)
            if (manager.ModelDefinition.Entities.ContainsKey(entityName))
            {
                var entity = manager.ModelDefinition.Entities[entityName];
                foreach (var poly in entity.Attributes.Where(a => a.Value is AttributeObjectDefinition typeobj && typeobj.AttributeType.Type == "polylookup" && typeobj.AttributeType.Split))
                {
                    var attr = poly.Value as AttributeObjectDefinition;
                    var reference = data[attr.LogicalName]?.ToString();

                    if (!string.IsNullOrEmpty(reference))
                    {
                        var referenceType = reference.Substring(0, reference.IndexOf(':'));
                        var referenceId = reference.Substring(referenceType.Length + 1);
                        data[$"{entity.LogicalName}{referenceType}references"] = new JArray(
                            new JObject(
                                new JProperty($"{referenceType}id", referenceId)
                                )
                            );
                    }
                }
            }


            var record = data.ToObject(type);
            logger.LogInformation("Adding {CLRType} from {rawData} to {typedData}", type.Name, data.ToString(), JsonConvert.SerializeObject(record));
            var a = this.Attach(record);
            a.State = EntityState.Added;
            return a;

        }

        public async Task<EntityEntry> AddOrReplace(string entityName, JToken data)
        {
            var type = manager.ModelDefinition.EntityDTOs[entityName];
            var record = data.ToObject(type);

            var keys = this.Model.FindEntityType(type).FindPrimaryKey().Properties.Select(c => (data as JObject).GetValue(c.PropertyInfo.GetCustomAttribute<DataMemberAttribute>()?.Name, StringComparison.OrdinalIgnoreCase)?.ToObject(c.PropertyInfo.PropertyType)).ToArray();
            //  this.Set(entityName).FindAsync()


            var db = await this.FindAsync(type, keys);
            if (db == null)
            {
                return this.Add(record);
            }
            else
            {
                var entry = this.Entry(db);
                entry.State = EntityState.Detached;
                return this.Update(record);
            }


        }

        public EntityEntry Remove(string entityName, JToken data)
        {
            var type = manager.ModelDefinition.EntityDTOs[entityName];
            var record = data.ToObject(type);

            return this.Remove(record);

        }
        public void Replace(string entityName, object entry, JToken data)
        {
            var type = manager.ModelDefinition.EntityDTOs[entityName];
            var record = data.ToObject(type);

            Entry(entry).CurrentValues.SetValues(record);

            // logger.LogInformation("Adding {CLRType} from {rawData} to {typedData}", type.Name, data.ToString(), JsonConvert.SerializeObject(record));
            // return this.Add(record);

        }



        public ValueTask<object> FindAsync(string entityName, params object[] keyValues)
        {

            if (!manager.ModelDefinition.EntityDTOs.ContainsKey(entityName))
            {
                throw new KeyNotFoundException($"The requested {entityName} was not part of model: {string.Join(", ", manager.ModelDefinition.EntityDTOs.Keys)}");
            }

            var type = manager.ModelDefinition.EntityDTOs[entityName];
            //  var record = data.ToObject(type);
            return this.FindAsync(type, keyValues);
            //  logger.LogInformation("Adding {CLRType} from {rawData} to {typedData}", type.Name, data.ToString(), JsonConvert.SerializeObject(record));
            // return this.Add(record);

        }
        public Type GetEntityType(string entityName)
        {
            if(manager.ModelDefinition.EntityDTOs.ContainsKey(entityName))
                return manager.ModelDefinition.EntityDTOs[entityName];
            return null;
        }
        public EntityEntry Update(string entityName, JToken data)
        {
            var type = manager.ModelDefinition.EntityDTOs[entityName];


             
            var record = data.ToObject(type);
            logger.LogInformation("Updating {CLRType} from {rawData} to {typedData}", type.Name, data.ToString(), JsonConvert.SerializeObject(record));




            var entity = this.Update(record);

            foreach (var prop in entity.Properties)
            {
                var logicalName = prop.Metadata.PropertyInfo.GetCustomAttribute<DataMemberAttribute>()?.Name;
                if (!string.IsNullOrEmpty(logicalName) && !prop.Metadata.IsPrimaryKey())
                    prop.IsModified = data[logicalName] != null;
            }


            foreach (var collection in entity.Collections)
            {
                var attr = collection.Metadata.PropertyInfo.GetCustomAttribute<JsonPropertyAttribute>();
                var deletedItems = data[$"{attr.PropertyName}@deleted"];
                if (deletedItems != null)
                {
                    foreach (var id in deletedItems)
                    {
                        //#if NET5_0
                        var related = Activator.CreateInstance(collection.Metadata.TargetEntityType.ClrType);
                        //var keys = collection.Metadata.TargetEntityType.GetKeys();
                        //var primary = collection.Metadata.TargetEntityType.FindPrimaryKey();

                        //var a = primary.GetPrincipalKeyValueFactory<Guid>().CreateFromKeyValues(new object[] { id.ToObject<Guid>() });

                        collection.Metadata.TargetEntityType.ClrType.GetProperty("Id").SetValue(related, id.ToObject<Guid>());
                        //#else
                        //                        var targetType = collection.Metadata.GetTargetType();
                        //                        var related = Activator.CreateInstance(targetType.ClrType);
                        //                        //var keys = collection.Metadata.TargetEntityType.GetKeys();
                        //                        //var primary = collection.Metadata.TargetEntityType.FindPrimaryKey();

                        //                        //var a = primary.GetPrincipalKeyValueFactory<Guid>().CreateFromKeyValues(new object[] { id.ToObject<Guid>() });

                        //                        targetType.ClrType.GetProperty("Id").SetValue(related, id.ToObject<Guid>());
                        //#endif



                        Attach(related);
                        Remove(related);
                    }
                }

            }
            return entity;

        }


    }
}
