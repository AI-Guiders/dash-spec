---
type: ADR
schema_version: 2
title: "Git catalog lifecycle as a built-in plugin"
description: >-
  Move Git catalog configuration and synchronization into a built-in plugin while preserving the
  existing TOML, WitDB, webhook, and cold-start behavior.
status: accepted
language: ru-RU
tags: [dashspec, adr, git, plugins]

dod:
  domain: host
  object: git-catalog
  decision: plugin-owned-module

boundaries:
  why: >-
    Git catalog settings, synchronization, background polling, webhook authentication, and their
    Control Center sections currently live in DashSpec.Host. This makes the composition root own
    a product capability and prevents the Control Center plugin from delegating the section to its
    domain owner.
  when: >-
    Applies to the optional Git catalog source configured by catalog_git. It does not move the
    catalog selected by the active `module host` unit in a `.ds` document, SQL/data-source
    connectors, the generic Host settings database, or the global Host access middleware.
  where:
    include:
      - plugins/DashSpec.Plugin.Git/**
      - src/DashSpec.Abstractions/Hosting/**
      - src/DashSpec.Host/Configuration/**
      - src/DashSpec.Host/Endpoints/**
      - src/DashSpec.Host/Middleware/**
      - src/DashSpec.Host/Services/Settings/**
      - plugins/DashSpec.Plugin.Git/Services/**
    exclude:
      - connectors/**

decision:
  what: >-
    DashSpec.Plugin.Git is a built-in product plugin. It owns the catalog_git settings model,
    Git clone/fetch/reset, sync coordination, safety-net polling, webhook HMAC/API-key validation,
    and the Catalog and Sync Control Center sections. The Host composition root registers the
    plugin and supplies neutral ports for the shared Host settings store, current catalog state,
    reload notification, and Host access validation. Host retains TOML file loading, the global
    middleware pipeline, and the narrow pass-through for POST /v1/admin/catalog/sync; the plugin
    contributes and implements that endpoint through the existing endpoint-contributor registry.
    The external data contract is preserved: [catalog_git], WitDB section catalog_git, the webhook
    route and Forge headers, the cold-start catalog selected by `module host`, and post-start synchronization.
  trade_off: >-
    The Host references the Git plugin assembly as a built-in module so Git remains available in
    every Host deployment without a bundle opt-in. The plugin depends on neutral contracts, not
    Host implementation types. Host still binds the plugin-owned settings model into its root
    configuration object, which keeps the established bootstrap format while leaving Git behavior
    with the plugin.

alternatives:
  - id: host-runtime-with-plugin-page
    option: Move only Catalog and Sync pages into a plugin and keep synchronization services in Host.
    why: >-
      This leaves the Git capability and its operational policy owned by the composition root; the
      page would still require Host-specific implementation types.
  - id: optional-git-plugin
    option: Load Git support only when listed in a runtime plugin bundle.
    why: >-
      Git catalog sync is part of the Host deployment capability and must work by default when
      catalog_git is configured; requiring a separate bundle opt-in would silently disable it.

invariants:
  - id: git-runtime-plugin-owned
    rule: >-
      Git clone/sync, background polling, webhook authentication, and Catalog/Sync section
      components live in DashSpec.Plugin.Git; Host contains only bootstrap and composition adapters.
    enforcement: test
  - id: git-wire-compatibility
    rule: >-
      The [catalog_git] keys, WitDB section name, webhook path, and Forge signature headers remain
      compatible while ownership moves.
    enforcement: test
  - id: plugin-auth-boundary
    rule: >-
      The Host middleware passes the Git webhook route to the Git plugin, and the plugin validates
      HMAC or the Host API key before starting a sync.
    enforcement: test

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: host/git-catalog/push-sync
    kind: extends
  - target: host/git-catalog/source
    kind: extends
  - target: host/control-center/witdb-settings
    kind: constrains
  - target: host/control-center/plugin-owned-sections
    kind: constrains

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Git/GitCatalogPlugin.cs
        member: GitCatalogPlugin
      role: enforces
      invariants: [git-runtime-plugin-owned]
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Git/GitCatalogPlugin.cs
        member: GitCatalogPlugin.MapEndpoints
      role: enforces
      invariants: [git-wire-compatibility, plugin-auth-boundary]
    - anchor:
        family: code
        file: src/DashSpec.Host/Middleware/DashSpecAccessMiddleware.cs
        member: DashSpecAccessMiddleware.IsAnonymousPath
      role: enforces
      invariants: [plugin-auth-boundary]
---
