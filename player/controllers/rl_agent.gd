extends AIController3D

var _get_obs: Callable
var _pop_reward: Callable
var _pop_done: Callable
var _pop_info: Callable
var _can_attack: bool
var last_action: Dictionary = {}


func init_bridge(
	get_obs_func: Callable,
	pop_reward_func: Callable,
	pop_done_func: Callable,
	pop_info_func: Callable,
	can_attack: bool
) -> void:
	_get_obs = get_obs_func
	_pop_reward = pop_reward_func
	_pop_done = pop_done_func
	_pop_info = pop_info_func
	_can_attack = can_attack


func get_obs() -> Dictionary:
	return _get_obs.call()


func get_obs_space() -> Dictionary:
	var obs = get_obs()
	var space = {}
	for key in obs.keys():
		space[key] = {"size": [len(obs[key])], "space": "box"}
	return space


func get_reward() -> float:
	return _pop_reward.call()


func get_done() -> bool:
	return _pop_done.call()


func get_info() -> Dictionary:
	return _pop_info.call()


func get_action_space() -> Dictionary:
	var space = {
		"movement": {"size": 2, "action_type": "continuous"},
		"rotation": {"size": 1, "action_type": "continuous"},
	}
	if _can_attack:
		space["attack"] = {"size": 2, "action_type": "discrete"}
	return space


func set_action(action) -> void:
	last_action = action


func get_last_action() -> Dictionary:
	return last_action
