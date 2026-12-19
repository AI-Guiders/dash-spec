---
type: ADR
schema_version: 2
title: "Control Center sections as plugin contributions"
description: >-
  Move the Control Center route into its own plugin and compose its sections from one shared
  registry so Host and product plugins can contribute without a parallel catalog.
status: accepted
language: ru-RU
tags: [dashspec, adr, control-center, plugins]

dod:
  domain: host
  object: control-center
  decision: plugin-owned-sections

boundaries:
  why: >-
    The Control Center page currently lives in DashSpec.Host and enumerates its sections in a
    static catalog. This conflicts with the Host-as-composition-root rule and prevents plugins
    from extending the surface without modifying Host.
  when: >-
    Applies to the Control Center route and its section navigation/content. Host retains the
    generic settings store, global access gate, and application composition. Domain modules own
    their sections and operations: the Git plugin owns catalog sync and webhook behavior, while
    the Links plugin owns the read-only links section.
  where:
    include:
      - plugins/DashSpec.Plugin.Admin/**
      - plugins/DashSpec.Plugin.Git/**
      - plugins/DashSpec.Plugin.Links/**
      - src/DashSpec.Abstractions/Plugins/**
      - src/DashSpec.Composition/Plugins/**
      - src/DashSpec.Host/**
    exclude:
      - src/DashSpec.Surface.Blazor/**

decision:
  what: >-
    The /admin page and navigation shell belong to DashSpec.Plugin.Admin. A single
    ControlCenterSectionDescriptor contract is registered through IDashSpecContributorRegistry.
    Host-owned sections (Access, Presentation, Monitoring & Logs, Export), Git-owned sections
    (Catalog, Sync), and the Links section register through this same API. The page reads the
    registry and renders each contribution; no second static catalog exists. The first registered
    section is the default route.
  trade_off: >-
    Host-specific content may use Host services, while Git and Links components depend only on
    plugin contracts and neutral viewer ports. Host remains responsible for shared settings
    persistence and the global access gate. Registration order determines navigation order and the
    default section.

alternatives:
  - id: host-page-with-plugin-slots
    option: Keep the Control Center page in Host and only allow plugins to add sections.
    why: >-
      This leaves the known page-ownership debt in place and teaches new UI contributors to add
      product pages to the composition root.
  - id: per-plugin-section-catalogs
    option: Let Host and each plugin expose separate section lists for the page to merge.
    why: >-
      Multiple catalogs duplicate discovery and ordering policy and can drift; one registry already
      provides plugin contribution and assembly discovery.

invariants:
  - id: one-section-registration-api
    rule: >-
      Host and plugins register Control Center sections through IDashSpecContributorRegistry;
      the navigation page must not maintain a second section list.
    enforcement: test
  - id: admin-route-plugin-owned
    rule: >-
      The /admin routes are declared in plugins/DashSpec.Plugin.Admin and not in DashSpec.Host.
    enforcement: test
  - id: unique-section-identifiers
    rule: >-
      The shared registry rejects duplicate section identifiers without regard to letter case.
    enforcement: test

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: plugins/composition/plugin-owned-routes
    kind: extends
  - target: host/control-center/witdb-settings
    kind: constrains
  - target: host/git-catalog/plugin-owned-module
    kind: constrains

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Plugins/IDashSpecContributorRegistry.cs
        member: IDashSpecContributorRegistry.AddControlCenterSection
      role: enforces
      invariants: [one-section-registration-api]
    - anchor:
        family: code
        file: src/DashSpec.Composition/Plugins/DashSpecContributorRegistry.cs
        member: DashSpecContributorRegistry.AddControlCenterSection
      role: enforces
      invariants: [unique-section-identifiers]
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Admin/Components/Pages/Admin.razor
        member: Admin
      role: subject
      invariants: [admin-route-plugin-owned, one-section-registration-api]
---
