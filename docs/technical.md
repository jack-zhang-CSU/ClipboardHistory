# 技术规范文档

## 技术栈
| 项目 | 选择 |
|------|------|
| 框架 | WPF (.NET 8) |
| 语言 | C# 12 |
| UI 模式 | MVVM（数据绑定 + 命令模式） |
| 数据库 | SQLite (Microsoft.Data.Sqlite) |
| 图片存储 | 本地文件系统 |
| 剪贴板监听 | Windows API (SetClipboardViewer) |

## 项目结构
```
ClipboardHistory/
├── App.xaml / App.cs               # 应用入口
├── MainWindow.xaml / MainWindow.cs # 主窗口
├── Models/
│   └── ClipboardItem.cs            # 数据模型
├── ViewModels/
│   └── MainViewModel.cs            # 主视图模型
├── Views/
│   └── ClipboardCard.xaml          # 卡片控件
├── Services/
│   ├── ClipboardMonitor.cs         # 剪贴板监听服务
│   ├── DatabaseService.cs          # 数据库操作
│   └── ImageService.cs             # 图片文件管理
├── Converters/
│   └── VariousConverters.cs        # 值转换器
└── Helpers/
    └── ClipboardHelper.cs          # 剪贴板工具
```

## 数据模型

### ClipboardItem（剪贴板记录表）
| 字段 | 类型 | 约束 | 说明 |
|------|------|------|------|
| Id | INTEGER | PK AUTOINCREMENT | 主键 |
| ContentType | INTEGER | NOT NULL | 0=文字, 1=图片 |
| TextContent | TEXT | NULL | 文字内容 |
| ImageFileName | TEXT | NULL | 图片文件名 |
| CreatedAt | TEXT | NOT NULL | ISO 8601 时间 |
| UpdatedAt | TEXT | NOT NULL | 最后更新时间 |
| IsPinned | INTEGER | NOT NULL DEFAULT 0 | 是否置顶 |
| IsDeleted | INTEGER | NOT NULL DEFAULT 0 | 是否删除 |

### 索引
- `IX_ClipboardItems_CreatedAt` ON CreatedAt DESC
- `IX_ClipboardItems_IsDeleted` ON IsDeleted
- `IX_ClipboardItems_TextContent` LIKE 搜索加速

## 数据流

### 写入流程
1. ClipboardMonitor 检测到剪贴板变化
2. 读取剪贴板内容（文字/图片）
3. 查询数据库是否有相同内容
   - 有：更新时间戳（UpdatedAt）
   - 无：新建记录写入数据库
4. 图片另存到 `%APPDATA%/ClipboardHistory/Images/` 目录

### 读取流程
1. MainViewModel.LoadHistory() 调用 DatabaseService
2. 查询条件：IsDeleted=0，按 IsPinned DESC, UpdatedAt DESC 排序
3. 搜索时追加 WHERE TextContent LIKE '%keyword%'
4. 结果绑定到 UI

### 清理流程
1. 启动时 + Timer 每小时触发
2. 计算 cutoff = DateTime.Now - RetentionDays
3. 标记 IsDeleted = 1 WHERE UpdatedAt < cutoff AND IsPinned = 0

## 接口设计

### DatabaseService
```
- InitDatabase()                    创建表结构
- InsertItem(item) → int           插入记录
- UpdateItem(item)                  更新记录
- SoftDeleteItem(id)                软删除
- GetHistory(keyword?, pinnedFirst?) → List<ClipboardItem>  查询历史
- GetByContentHash(contentType, hash) → ClipboardItem?     去重查询
- CleanExpired(retentionDays)       清理过期
- SetPinned(id, isPinned)           设置置顶
```

### ImageService
```
- SaveImage(bitmapSource) → string   保存图片，返回文件名
- LoadImage(fileName) → BitmapSource  加载图片
- GetImagePath(fileName) → string     获取完整路径
- DeleteImage(fileName)               删除图片
```

### ClipboardMonitor
```
- Start() / Stop()                  启停监听
- OnClipboardChanged event          剪贴板变化事件
```
