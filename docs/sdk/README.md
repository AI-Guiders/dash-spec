# DashSpec SDK (plugin authors)

Normative boundary: [plugins/abstractions/sdk](../../design/plugins/abstractions/sdk.md).

## What you build

| Plugin kind | Interface (in `DashSpec.Abstractions`) | Deploy folder |
|-------------|----------------------------------------|---------------|
| Data source | `IConnectorPlugin`, `IDataSourceConnector` | `connectors/` |
| Dataflow transform | `ITransformPlugin`, `IDataFlowTransform` (data/transform/plugins) | `transforms/` |
| Semantic type | `ITypePlugin`, `IValueType` (data/types/plugins) | `transforms/` or `plugins/` |
| Host extension (card/viz) | `IDashSpecPlugin`, … | `plugins/` |

## What you must not reference

`DashSpec.Core`, `DashSpec.Modeling.*`, `DashSpec.Execution.*`, `DashSpec.Host` — internal; will break without semver notice.

## Package (phased)

```xml
<PackageReference Include="DashSpec.Abstractions" Version="0.2.*" />
```

Meta package `DashSpec.Sdk` will aggregate Abstractions + templates when S1/S2 in plugins/abstractions/sdk ship.

## Manifest

Same runtime TOML as dashboards — `[[plugins.load]]` with `id` + `path` ([data/connectors/as-plugins](../../design/data/connectors/as-plugins.md)).

## Monorepo samples

- `connectors/DashSpec.Connector.SqlServer`
- `connectors/DashSpec.Connector.Postgres`

Copy output dll beside Host or point `path` in manifest.

## Stdlib first

Most dashboards use builtin connector/transform/type ids only. Custom dll is for the ~5% case ([data/types/plugins personas](../../design/data/types/plugins.md)).
