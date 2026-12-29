namespace GenBall.UI
{
    /// <summary>
    /// UI 事件总线键定义（enum 避免 ID 重复）
    /// 配合 UIManager.Instance.UIEventRouter 使用
    /// </summary>
    public enum UIEventKey : int
    {
        // ===== LoadingForm 事件 =====

        /// <summary>LoadingForm 已打开并绑定完成</summary>
        LoadingForm_Opened = 1,

        /// <summary>LoadingForm 进度更新，参数 float progress (0-1)</summary>
        LoadingForm_ProgressUpdate = 2,

        /// <summary>请求关闭 LoadingForm</summary>
        LoadingForm_CloseRequest = 3,

        /// <summary>LoadingForm 已关闭</summary>
        LoadingForm_Closed = 4,

        // ===== StartForm 事件 =====

        /// <summary>开始新游戏</summary>
        StartForm_NewGame = 10,

        /// <summary>继续上次游戏</summary>
        StartForm_Continue = 11,

        /// <summary>加载存档（TODO: 存档选择 UI 完成后传入 int saveIndex）</summary>
        StartForm_LoadGame = 12,

        /// <summary>请求关闭 StartForm</summary>
        StartForm_CloseRequest = 13,
        StartForm_Relay = 14,

        // ===== SaveSlotForm 事件 =====

        /// <summary>SaveSlotForm 返回按钮</summary>
        SaveSlotForm_Back = 30,

        /// <summary>SaveSlotForm 槽位选中，参数 int saveIndex</summary>
        SaveSlotForm_SlotSelected = 31,

        // ===== GM Console (20-22) =====

        /// <summary>GM Console 提交命令</summary>
        GMConsole_Submit = 20,

        /// <summary>GM Console 关闭请求</summary>
        GMConsole_Close = 21,

        // ===== BonfireForm (40-49) =====

        /// <summary>菜单项被点击，参数 BonfireMenuAction</summary>
        BonfireForm_ItemClicked = 40,

        /// <summary>请求关闭 BonfireForm（ESC 或距离超限）</summary>
        BonfireForm_CloseRequested = 41,

        /// <summary>导航到上一个菜单项</summary>
        BonfireForm_NavigateUp = 42,

        /// <summary>导航到下一个菜单项</summary>
        BonfireForm_NavigateDown = 43,

        /// <summary>确认当前选中菜单项</summary>
        BonfireForm_Confirm = 44,
    }
}
