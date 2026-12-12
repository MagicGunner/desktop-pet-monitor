# 邮箱助手 · Email assistant

邮箱功能默认未配置。应用没有内置 OAuth 客户端，也不需要浏览器 Cookie。请在自己的电脑上配置账号。不要将密码、授权码或令牌发给项目维护者。截图与验收使用本机测试数据。

## Gmail

1. 登录 [Google Cloud 控制台](https://console.cloud.google.com/)，创建或选择项目。在 API 和服务中启用 Gmail API。
2. 在 Google Auth Platform 填写应用信息，按实际账号选择受众。外部应用处于测试状态时，把自己的 Gmail 地址加到测试用户。在数据访问中配置范围 `https://www.googleapis.com/auth/gmail.metadata`。组织策略可能限制授权。
3. 在客户端中创建 **桌面应用** 类型的 OAuth 客户端。记录 Client ID 和 Google 提供的客户端密钥（如果有）。不要选择网页类型，不用搭建网站。
4. 打开 Settings → Email → Add account，选择 Gmail，输入主邮箱地址和 Client ID。有客户端密钥时填入专用密码框。选择「保存并授权」，在系统浏览器中核对账号和只读元数据范围。应用使用随机端口的 127.0.0.1 回调、随机 state 和 S256 PKCE，三分钟后超时。
5. 返回应用检查 Connected 和最近同步时间。授权账号与主地址不一致时需重新授权。使用测试客户端可能需要周期性重新授权。

首次同步读取 profile 的 historyId 和收件箱未读数。后续使用 [History API](https://developers.google.com/workspace/gmail/api/reference/rest/v1/users.history/list) 分页拉取新增消息，只读发件人、主题、标签和内部时间。历史游标过期后按[同步指南](https://developers.google.com/workspace/gmail/api/guides/sync)重新建立基线，不补发此前邮件。参阅 [Google 原生应用授权](https://developers.google.com/identity/protocols/oauth2/native-app) 与 [metadata 权限](https://developers.google.com/workspace/gmail/api/reference/rest/v1/users.messages/get)。

## Outlook / Microsoft 365

1. 进入 [Microsoft Entra 管理中心](https://entra.microsoft.com/)，选择应用注册 → 新注册。选择允许组织和个人 Microsoft 账号的受众，应用使用 common 端点。
2. 身份验证 → 添加平台 → 移动和桌面应用。配置回调 `http://localhost`。使用桌面公共客户端，无需客户端密钥。
3. 在 API 权限 → Microsoft Graph → 委托的权限中选择 `Mail.ReadBasic`。本应用通过 `offline_access` 请求刷新能力。无需发送或写权限。若组织要求管理员同意，请遵循组织流程。
4. 复制应用程序（客户端）ID。在 Email 页面选择 Outlook / Microsoft 365，输入账号和 ID，保存并授权。在浏览器选择相同账号。邮箱地址用作登录提示和显示标签。无需额外的用户资料权限，因此请自行核对登录账号。
5. 首次遍历 Inbox 的所有增量页，丢弃历史内容。大型邮箱可能需要较长时间。后续按 deltaLink 增量读取新增邮件，使用不可变 ID 去重，另查未读总数。失效游标会重建基线。

参考 [Microsoft 授权码流程](https://learn.microsoft.com/en-us/entra/identity-platform/v2-oauth2-auth-code-flow)、[消息增量查询](https://learn.microsoft.com/en-us/graph/delta-query-messages) 和 [不可变 ID](https://learn.microsoft.com/en-us/graph/outlook-immutable-id)。

## IMAP

在 QQ、163 或企业邮箱的账号设置中开启 IMAP，按服务商提示生成独立授权码或应用密码。将服务商提供的服务器地址、端口和账号填入 IMAP 表单。默认使用 993 和 SSL/TLS，服务要求 STARTTLS 时一般使用 143。必须使用受信任的 TLS 连接。请使用 INBOX 或服务商映射后的收件箱名称。未配置授权码时不发起连接。通用 IMAP 当前走应用密码，强制 OAuth 的服务请使用上面的专用入口。

首次保存 UIDVALIDITY 和 UIDNEXT。后续在只读文件夹查询新增 UID 和未读总数，UIDVALIDITY 变化时重新建立基线。点击打开会调用系统注册的 imap 或 imaps 客户端，能否直达邮件取决于客户端的 UID 链接支持。

## 通知和故障排查

- 默认两分钟一次，另可选 1、5、10、15 分钟。后台按 15 秒时间片检查到期账号。网络错误间隔逐步增加，限流时遵守服务端的等待时间，必要时重新授权。手动同步不会绕过限流。
- 每个账号可启停同步或仅关闭通知。白名单、黑名单匹配完整地址，主题关键词做包含匹配，多项用逗号分隔，排除优先。免打扰使用设备本地时间，起止相同表示关闭。安静时段内仍更新未读数，不补发通知。
- 首次连接、主动重新授权或游标无效时建立新基线。同步失败会显示状态，未读组件不把缺失数据当作零。过滤规则只影响随后的通知。
- 默认显示发件人与主题，也可隐藏主题或仅显示未读数。不会请求正文、附件或摘要。只有点击「打开邮件」才交给系统处理。完成只标记本地通知。邮件客户端自身可能在打开邮件时标为已读。
- 停用后仍可恢复。移除账号会删除应用中的活动游标、关联历史和本机凭据。如需撤销服务端授权，请同时到服务商的账号安全页面撤销。
- 参阅[数据与隐私](PRIVACY.md)。

## English quick start

Email is opt-in. Register a Google **Desktop** OAuth client with Gmail API enabled and the gmail.metadata scope, or a Microsoft public desktop client with http://localhost, delegated Mail.ReadBasic and offline_access. Use **Save & authorize** with the exact account and client ID. Enter a Google client secret locally if issued. For IMAP, enable the service and use an app password with implicit TLS or mandatory STARTTLS. Initial sync establishes a silent baseline. Use **Sync now** after a network interruption. Check the connection state before relying on notifications.
