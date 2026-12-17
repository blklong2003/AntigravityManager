const ANTIGRAVITY_EXTRA_INSTALL_DIR = String.raw``

function main(config) {
  applyAntigravityPolicy(config)
  return config
}

function applyAntigravityPolicy(config) {
  const nodeNames = [...new Set((config.proxies ?? [])
    .map(proxy => proxy.name)
    .filter(name => typeof name === 'string' && name.length > 0))]
  if (nodeNames.length === 0) {
    throw new Error('当前订阅没有具体节点，请先导入包含 proxies 的配置。')
  }

  const groups = config['proxy-groups'] ??= []
  const listeners = config.listeners ??= []
  const rules = config.rules ??= []
  const preferredNodes = nodeNames.filter(name =>
    /家宽|residential/i.test(name) &&
    /🇺🇸|🇯🇵|美国|日本|\b(?:US|JP|Japan|United States)\b/i.test(name))
  const antigravityOptions = [...preferredNodes, ...nodeNames.filter(name => !preferredNodes.includes(name))]
  const japanNodes = nodeNames.filter(name =>
    /🇯🇵|日本|东京|東京|大阪|\b(?:JP|Japan|Tokyo|Osaka)\b/i.test(name))
  const panels = [
    { name: 'Antigravity', port: 17893, nodes: antigravityOptions }
  ]
  if (ANTIGRAVITY_EXTRA_INSTALL_DIR) {
    panels.push({ name: 'Antigravity_extra', port: 17894, nodes: antigravityOptions })
  }
  if (japanNodes.length > 0) {
    panels.push({ name: '🌐 Chrome 日区', port: 17892, nodes: japanNodes })
  }

  const portFields = ['port', 'socks-port', 'mixed-port', 'redir-port', 'tproxy-port']
  for (const panel of panels) {
    if (nodeNames.includes(panel.name) || groups.some(group => group.name === panel.name)) {
      throw new Error(`出站名称已被占用：${panel.name}`)
    }
    if (portFields.some(field => Number(config[field]) === panel.port) ||
        listeners.some(listener => listener.name === panel.name || Number(listener.port) === panel.port)) {
      throw new Error(`代理入口已被占用：${panel.name} (${panel.port})`)
    }
  }

  const executables = [
    'Antigravity.exe',
    'resources\\bin\\language_server.exe',
    'resources\\bin\\agy-desktop-helper.exe',
    'resources\\bin\\agy-desktop-rtc.exe'
  ]
  const primaryRules = executables.map(path => `PROCESS-NAME,${path.split('\\').pop()},Antigravity`)
  const extraRules = ANTIGRAVITY_EXTRA_INSTALL_DIR
    ? executables.map(path => `PROCESS-PATH,${ANTIGRAVITY_EXTRA_INSTALL_DIR}\\${path},Antigravity_extra`)
    : []
  rules.unshift(...extraRules, ...primaryRules)

  for (const panel of panels) {
    groups.push({ name: panel.name, type: 'select', proxies: [...panel.nodes] })
    listeners.push({
      name: panel.name,
      type: 'mixed',
      port: panel.port,
      listen: '127.0.0.1',
      proxy: panel.name
    })
  }
}
