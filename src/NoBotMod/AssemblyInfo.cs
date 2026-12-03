using CesiumLoader.SDK.Manifests;

[assembly: ModManifest(
    "缺人时不补人机",
    "1.2.4",
    "TenkinMori",
    "在自定义房间里控制是否补全人机：房间界面左侧可切换 是/否，选择会被记住。",
    Permissions = ModPermission.ReadGameState | ModPermission.ModifyGameState | ModPermission.Network | ModPermission.InterceptOutgoingRpc,
    SdkVersion = "3.1.1")]
