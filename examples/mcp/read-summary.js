// Async body passed as cy_tools_execute.code. No Node.js or shell runtime.
const targets = await tools.call('hub.targets', {});
const tasks = await tools.call('hub.tasks', {});
return { targetCount: targets.items.length, tasks: tasks.items };
