import { createRequire } from 'node:module'
import { pathToFileURL } from 'node:url'
import path from 'node:path'
import { createInterface } from 'node:readline'

const local = createRequire(path.resolve('language/package.json'))
const { getLlama, LlamaChatSession } = await import(pathToFileURL(local.resolve('node-llama-cpp')).href)
const llama = await getLlama({ gpu:false, build:'never', progressLogs:false })
const model = await llama.loadModel({ modelPath:path.resolve('llm/Qwen3-4B-Instruct-2507-Q4_K_M.gguf'), gpuLayers:0 })
const ctx = await model.createContext({ contextSize:1024, threads:5 })
async function select([a,b]) {
  const seq = ctx.getSequence()
  const session = new LlamaChatSession({ contextSequence:seq,
    systemPrompt:'你是中文卡牌赛事解说编辑。选出更自然、简洁、重点清晰的现场口播。只返回 A 或 B。' })
  try {
    const answer = await session.prompt('A '+a+'\nB '+b, { maxTokens:3, temperature:0 })
    return answer.trim() === 'B' ? 'B' : 'A'
  } finally {
    session.dispose()
    await seq.dispose()
  }
}
await select(['现在是场间时间。','比赛稍后继续。'])
console.log('READY')
for await (const line of createInterface({ input:process.stdin, terminal:false })) {
  console.log(await select(JSON.parse(line)))
}
