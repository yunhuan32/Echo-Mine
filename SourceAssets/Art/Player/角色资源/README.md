# 九位角色资源说明

- 游戏直接读取工程下 Assets/Resources/CharacterArt 的定稿文件。Cards 是九张卡面，Portraits 是九张透明立绘，Animations 是每个角色的五条动作序列。主界面和房间背景分别为 MainMenu.png 和 Room.png。
- 本目录保留角色的立绘原稿、造型参考、完整图集和定位信息。每个角色的 Sprite 目录内有 512×640 图集，五行依次为待机、奔跑、奔跑开枪、站立开枪和空手投掷。每行四帧，每帧 128×128，朝左，播放速度依次为每秒 4、10、10、12、9 帧。锚点定义在 atlas.json 内。
- 角色参考图与动作说明在上一级目录。投掷物和特效由游戏单独绘制。

## 角色枪械

- Claude：AWP
- DeepSeek：H&K MSG90
- GLM：SSG 08
- GPT：AK-12
- Grok：Negev 机枪
- Kimi：FAMAS
- Qwen：HK416
- Seedance：95式自动步枪（卡面）
- 哈基米：M4A1
