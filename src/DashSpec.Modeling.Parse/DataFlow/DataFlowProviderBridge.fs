namespace DashSpec.Modeling.Parse.DataFlow

module DataFlowProviderBridge =

    let isInfer (binding: DataFlowProviderBinding) =
        match binding with
        | DataFlowProviderBinding.Infer -> true
        | DataFlowProviderBinding.Named _ -> false

    let tryNamedId (binding: DataFlowProviderBinding) =
        match binding with
        | DataFlowProviderBinding.Named id -> Some id
        | DataFlowProviderBinding.Infer -> None
